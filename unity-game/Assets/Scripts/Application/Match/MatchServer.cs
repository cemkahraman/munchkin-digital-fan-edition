using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Authoritative lobby, match initialization and seat-scoped card updates.</summary>
    public sealed partial class MatchServer
    {
        private readonly ICardCatalogLoader _catalogLoader;
        private readonly IServerClock _calendar;
        private readonly IMonotonicClock _monotonicClock;
        private readonly IDomainEventBus _events;
        private readonly ITradeObligationQuery _tradeObligations;
        private PendingTradeOffer _pendingTrade;
        private int _thiefStealNonce;
        private readonly PrivacyGate _privacy = new PrivacyGate();
        private CardDeckEngine _deck;
        private PrivateDeckPeekService _peek;
        private readonly PlayerId _organizer;

        public MatchServer(PlayerId organizer, ICardCatalogLoader catalogLoader, IServerClock calendar,
            IMonotonicClock monotonicClock, IDomainEventBus events, ITradeObligationQuery tradeObligations = null)
        {
            _organizer = organizer;
            Lobby = new LobbySessionStateMachine(organizer);
            _catalogLoader = catalogLoader ?? throw new ArgumentNullException(nameof(catalogLoader));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _monotonicClock = monotonicClock ?? throw new ArgumentNullException(nameof(monotonicClock));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _tradeObligations = tradeObligations;
        }

        public LobbySessionStateMachine Lobby { get; }
        public long TimerTicks => _monotonicClock.CurrentTicks;
        public double ElapsedTimerMilliseconds(long since) => _monotonicClock.ElapsedMillisecondsSince(since);

        /// <summary>Validates the selected packages and deals to the frozen seats before starting.</summary>
        public bool TryStart(PlayerId requester, ulong matchSeed)
        {
            if (!Lobby.CanStart(requester) || matchSeed == 0)
                return false;

            LoadedCardCatalog catalog = _catalogLoader.LoadAndValidate(Lobby.EnabledExpansions, true);
            var deck = new CardDeckEngine(matchSeed, catalog, _events);
            _movementSubscription = _events.Subscribe<CardOwnershipOrZoneChangedEvent>(OnCardMovement);
            var turn = new TurnStateMachine(deck, _events);
            var characters = Lobby.Seats.ToDictionary(seat => seat.Id, seat =>
                new CharacterState(seat.Id, seat.Gender == LobbyGender.Female ? "female" : "male", deck));
            turn.Initialize(matchSeed, Lobby.Seats.Select(seat => seat.Id).ToArray());
            _characters = characters;
            _deck = deck;
            _turn = turn;
            _peek = new PrivateDeckPeekService(deck);
            _cardResolution = new CardResolutionQueue(deck, new CardPlayLegalityValidator(), _events);
            InitializeDeath(deck, turn, matchSeed);
            InitializeSession(matchSeed, catalog);
            Lobby.Start();
            return true;
        }

        /// <summary>Applies card bonus rules using the server calendar for date conditions.</summary>
        public int CalculateCardBonus(CardDefinition definition, in CardBonusIdentity identity,
            bool ignoreRestrictions = false, bool hasCursedThingy = false, int attachedEnhancerBonus = 0) =>
            CardBonusCalculator.Calculate(definition, in identity, ignoreRestrictions, hasCursedThingy,
                attachedEnhancerBonus, _calendar.UtcNow.DayOfWeek);

        /// <summary>Opens the private preview for an already resolving map card.</summary>
        public bool TryOpenMapPreview(PlayerId requester, CardInstanceId map) =>
            _peek != null && IsHuman(requester) && _peek.TryOpen(requester, map);

        /// <summary>Applies the active map player's confirmed top-first order.</summary>
        public bool TryApplyMapOrder(PlayerId requester, IReadOnlyList<CardInstanceId> order) =>
            _peek != null && IsHuman(requester) && _peek.TryApply(requester, order);

        /// <summary>Creates a trade preview from a card currently held by the requesting human.</summary>
        public PrivateTradePreviewDto CreateTradePreview(PlayerId requester, PlayerId counterparty, CardInstanceId card)
        {
            if (_deck == null || !IsHuman(requester) || !IsHuman(counterparty))
                return null;
            return _privacy.CreateTradePreview(_deck, requester, counterparty, card);
        }

        /// <summary>Projects state for a human recipient identified by the server transport boundary.</summary>
        public MatchClientUpdate GetClientUpdate(PlayerId recipient, PrivateTradePreviewDto preview = null)
        {
            if (_deck == null || !IsHuman(recipient))
                throw new InvalidOperationException("The recipient is not an active human seat.");

            return _privacy.Project(_deck.Cards, recipient, preview, _peek);
        }

        /// <summary>Creates a table update suitable for distribution to every client.</summary>
        public PublicTableDeltaDto GetPublicTable() =>
            _privacy.ProjectPublic((_deck ?? throw new InvalidOperationException("The match has not started.")).Cards);

        public ClientMatchState CreateClientState(PlayerId recipient)
        {
            if (!IsHuman(recipient))
                throw new ArgumentException("Unknown human recipient.", nameof(recipient));
            ClientViewState view = _deck == null
                ? new ClientViewState(recipient, Array.Empty<VisibleCard>(), new Dictionary<PlayerId, int>(), Array.Empty<VisibleCard>())
                : GetClientUpdate(recipient).View;
            if (_deck != null)
            {
                var projectedCards = view.Cards
                    .Where(card => card.Zone != CardZone.InDiscard)
                    .Select(card => new VisibleCard(card.Id, card.CardId,
                        card.OwnerId, card.Zone, card.DeckType, HasCursedThingy(card.Id),
                        _cheats?.IsCheated(card.Id) == true, _hirelings?.IsCarried(card.Id) == true))
                    .Concat(_deck.ReadDiscard(CardDeckType.Door)
                        .Select(c => new VisibleCard(c.Id, c.Definition.CardId, null, CardZone.InDiscard, CardDeckType.Door)))
                    .Concat(_deck.ReadDiscard(CardDeckType.Treasure)
                        .Select(c => new VisibleCard(c.Id, c.Definition.CardId, null, CardZone.InDiscard, CardDeckType.Treasure)));
                view = new ClientViewState(view.Viewer, projectedCards,
                    view.HandCounts.ToDictionary(pair => pair.Key, pair => pair.Value), view.PrivateDoorPeek,
                    view.HandDoorCounts.ToDictionary(pair => pair.Key, pair => pair.Value),
                    view.HandTreasureCounts.ToDictionary(pair => pair.Key, pair => pair.Value));
            }
            var order = _seatOrder ?? Lobby.Seats.Select(seat => seat.Id).ToArray();
            var seats = order.Select(id =>
            {
                LobbySeat seat = Lobby.Seats.First(item => item.Id == id);
                return new ClientSeatState(id, seat.Name, seat.IsBot, (int)seat.Gender, seat.IsReady,
                    GetPlayerLevel(id) ?? 1, GetTotalGearBonus(id), IsAwaitingRespawn(id),
                    _handoff == null ? (int)(seat.IsBot ? SeatControl.PermanentBot : SeatControl.ConnectedHuman) : (int)_handoff.GetControl(id),
                    seat.Avatar, GetActiveCurses(id));
            });
            return new ClientMatchState(view, seats, CurrentTurnPhase ?? TurnPhase.MatchInit, ActiveTurnPlayer,
                CurrentTurnNumber, ReactionRemainingMilliseconds, EscapeRemainingMilliseconds,
                CurrentTurnPhase == TurnPhase.Charity && ActiveTurnPlayer == recipient
                    ? CharityPhaseResolver.CountExcess(_deck.Cards, recipient, _characters[recipient].IsDwarf) : 0,
                _combat, CreatePublicPiles(), ActionNotice, _deck == null ? null : CreateMovements(view), _pendingTrade);
        }

        public bool TryApplyCommand(PlayerId sender, MatchCommand command)
        {
            if (command == null || !Lobby.Seats.Any(seat => seat.Id == sender && !seat.IsBot))
                return false;
            return ApplySeatCommand(sender, command);
        }

        private bool ApplySeatCommand(PlayerId sender, MatchCommand command)
        {
            switch (command.Kind)
            {
                case MatchCommandKind.SetProfile:
                    return Enum.IsDefined(typeof(LobbyGender), command.Value) &&
                        Lobby.TrySetProfile(sender, command.Text, (LobbyGender)command.Value);
                case MatchCommandKind.SetAvatar: return Lobby.TrySetAvatar(sender, command.Value);
                case MatchCommandKind.SetReady:
                    return command.Value is 0 or 1 && Lobby.TrySetReady(sender, command.Value == 1);
                case MatchCommandKind.SetRules:
                    return command.Value >= 0 && command.Value <= 3 && Lobby.TrySetRules(sender,
                        (command.Value & 1) == 0 ? new[] { "base_game" } : new[] { "base_game", "unnatural_axe" },
                        (command.Value & 2) != 0);
                case MatchCommandKind.StartMatch: return TryStart(sender, command.Seed);
                case MatchCommandKind.KickDoor: return TryKickOpenTheDoor(sender);
                case MatchCommandKind.ClaimCombatVictory: return TryChooseCombatVictory(sender, command.Value);
                case MatchCommandKind.RunAway: return TryChooseCombatEscape(sender, command.Value);
                case MatchCommandKind.PlayCombatCard: return TryPlayCombatCard(sender, command.Card, command.Value, command.OtherCard, command.Target);
                case MatchCommandKind.PlaySpecialCard:
                    return TryPlaySpecialCard(sender, command.Card, command.OtherCard, command.Target, command.Value,
                        command.Cards.Select(c => c.Card).ToArray());
                case MatchCommandKind.OfferCombatHelp:
                    if (!command.Target.HasValue) return TryRequestOpenCombatHelp(sender);
                    return sender != _combat?.Owner
                        ? TrySubmitHelpBid(sender, command.Value)
                        : TryOfferCombatHelp(sender, command.Target.Value, command.Value);
                case MatchCommandKind.RespondCombatHelp:
                    if (command.Target.HasValue && command.Value == 1 && sender == _combat?.Owner)
                        return TryAcceptHelpBid(sender, command.Target.Value);
                    return TryRespondCombatHelp(sender, command.Value == 1);
                case MatchCommandKind.RespondCombatVictory: return TryRespondCombatVictory(sender, command.Value == 1);
                case MatchCommandKind.PlayGoUpLevel: return TryPlayGoUpLevel(sender, command.Card, command.Target, command.Value);
                case MatchCommandKind.ModifyEscapeDie: return TryModifyEscapeDie(sender, command.Card, command.Value);
                case MatchCommandKind.PlayGarageSale:
                    return TryPlayGarageSale(sender, command.Card, command.OtherCard, command.Cards.Select(c => c.Card).ToArray());
                case MatchCommandKind.ClericResurrect: return TryClericResurrect(sender, command.Card);
                case MatchCommandKind.SellItems: return TrySellItems(sender, command.Cards.Select(c => c.Card).ToArray());
                case MatchCommandKind.PlayCurse: return command.Target.HasValue && TryPlayCurse(sender, command.Card, command.Target.Value);
                case MatchCommandKind.UseClassAbility:
                    return Enum.IsDefined(typeof(ClassAbilityKind), (byte)command.Value) &&
                        TryUseClassAbility(sender, (ClassAbilityKind)command.Value, command.Card, command.Target, command.OtherCard);
                case MatchCommandKind.ProposeTrade:
                    return command.Target.HasValue && TryProposeTrade(sender, command.Target.Value, command.Card, command.OtherCard);
                case MatchCommandKind.RespondTrade:
                    return TryRespondTrade(sender, command.Value == 1);
                case MatchCommandKind.ResolveDoor: return TryResolveRevealedDoor(sender);
                case MatchCommandKind.LookForTrouble: return TryLookForTrouble(sender, command.Card);
                case MatchCommandKind.LootRoom: return TryLootTheRoom(sender);
                case MatchCommandKind.EndTurn: return TryEndTurn(sender);
                case MatchCommandKind.Charity:
                    return TryDistributeCharity(sender, command.Cards.Select(card =>
                        new CharityDistribution(card.Card, card.Recipient)).ToArray());
                case MatchCommandKind.PlayIdentity:
                    return TryPlayIdentityCard(sender, command.Card,
                        command.OtherCard.Value == 0 ? (CardInstanceId?)null : command.OtherCard);
                case MatchCommandKind.RemoveIdentity: return TryRemoveIdentityCard(sender, command.Card);
                case MatchCommandKind.Equip: return TryEquipItem(sender, command.Card);
                case MatchCommandKind.SwapEquipment: return TrySwapEquipment(sender, command.Card, command.OtherCard);
                case MatchCommandKind.Stow: return TryStowEquipment(sender, command.Card);
                case MatchCommandKind.Pickup: return TryPickupEquipment(sender, command.Card);
                case MatchCommandKind.SelectIdentity: return TryResolveIdentityChoice(sender, command.Card);
                case MatchCommandKind.SelectBigItem: return TryResolveBigItemChoice(sender, command.Card);
                case MatchCommandKind.SelectHandItems: return TryResolveHandChoice(sender, command.Cards.Select(card => card.Card).ToArray());
                case MatchCommandKind.PlayHireling: return TryPlayHireling(sender, command.Card);
                case MatchCommandKind.AssignHirelingItem: return TryAssignHirelingItem(sender, command.Card);
                case MatchCommandKind.ReleaseHireling: return TryReleaseHireling(sender);
                case MatchCommandKind.AttachCheat: return TryAttachCheat(sender, command.Card, command.OtherCard);
                case MatchCommandKind.AttachEnhancer: return TryAttachItemEnhancer(sender, command.Card, command.OtherCard);
                case MatchCommandKind.CleanseItem: return TryCleanseCursedItem(sender, command.Card, command.OtherCard);
                case MatchCommandKind.TakeDeathLoot: return TryTakeDeathLoot(sender, command.Card);
                case MatchCommandKind.Exile: return TryExileRevealedCard(sender, command.Card, command.OtherCard).Applied;
                case MatchCommandKind.VoteForBot:
                    return command.Target.HasValue && command.Value is 0 or 1 && VoteForBot(command.Target.Value, sender, command.Value == 1);
                default: return false;
            }
        }

        private bool IsHuman(PlayerId id) => Lobby.Seats.Any(seat => seat.Id == id && !seat.IsBot);

        private bool IsTradeableTableItem(CardInstanceId id, PlayerId expectedOwner)
        {
            if (id.Value == 0 || !_deck.TryGetCard(id, out CardInstance card))
                return false;
            return card.OwnerId == expectedOwner &&
                card.Zone is (CardZone.Equipped or CardZone.InBackpack) &&
                card.Definition.Category == CardCategory.Equipment &&
                !HasCursedThingy(id) &&
                !_hirelings.IsCarried(id) &&
                !_cheats.IsCheated(id) &&
                _tradeObligations?.IsCardSoftLocked(id) != true;
        }

        private bool TryProposeTrade(PlayerId from, PlayerId to, CardInstanceId offeredCard, CardInstanceId requestedCard)
        {
            if (_turn == null || _characters == null || _deck == null ||
                _turn.Phase is (TurnPhase.CombatSubflow or TurnPhase.DeathLooting) ||
                from == to || !CanControlSeat(from) || IsAwaitingRespawn(from) ||
                !_characters.ContainsKey(to) || IsAwaitingRespawn(to) ||
                _pendingTrade != null)
                return false;
            if (offeredCard.Value == 0 && requestedCard.Value == 0)
                return false;
            if (offeredCard.Value != 0 && !IsTradeableTableItem(offeredCard, from))
                return false;
            if (requestedCard.Value != 0 && !IsTradeableTableItem(requestedCard, to))
                return false;

            _pendingTrade = new PendingTradeOffer(from, to, offeredCard, requestedCard);
            ActionNotice = $"{SeatDisplayName(from)} → {SeatDisplayName(to)} eşya takası teklif etti.";
            return RecordAcceptedAction(from, true);
        }

        private bool TryRespondTrade(PlayerId responder, bool accept)
        {
            if (_pendingTrade == null || _turn == null || _deck == null ||
                _turn.Phase is (TurnPhase.CombatSubflow or TurnPhase.DeathLooting))
                return false;

            PendingTradeOffer offer = _pendingTrade;
            if (!accept)
            {
                if (responder != offer.To && responder != offer.From)
                    return false;
                _pendingTrade = null;
                ActionNotice = responder == offer.From
                    ? $"{SeatDisplayName(offer.From)} takas teklifini iptal etti."
                    : $"{SeatDisplayName(offer.To)} takas teklifini reddetti.";
                return RecordAcceptedAction(responder, true);
            }

            if (responder != offer.To || !CanControlSeat(offer.To) || IsAwaitingRespawn(offer.To) ||
                IsAwaitingRespawn(offer.From))
                return false;
            if (offer.OfferedCard.Value != 0 && !IsTradeableTableItem(offer.OfferedCard, offer.From))
            {
                _pendingTrade = null;
                return false;
            }
            if (offer.RequestedCard.Value != 0 && !IsTradeableTableItem(offer.RequestedCard, offer.To))
            {
                _pendingTrade = null;
                return false;
            }

            if (offer.OfferedCard.Value != 0)
                TransferTableItemToBackpack(offer.OfferedCard, offer.From, offer.To, CardZoneChangeReason.TradeDelivery);
            if (offer.RequestedCard.Value != 0)
                TransferTableItemToBackpack(offer.RequestedCard, offer.To, offer.From, CardZoneChangeReason.TradeDelivery);

            _pendingTrade = null;
            ActionNotice = $"{SeatDisplayName(offer.From)} ve {SeatDisplayName(offer.To)} eşya takasını tamamladı!";
            return RecordAcceptedAction(responder, true);
        }

        private bool TransferTableItemToBackpack(CardInstanceId cardId, PlayerId fromOwner, PlayerId toOwner, CardZoneChangeReason reason)
        {
            if (!_deck.TryGetCard(cardId, out CardInstance card))
                return false;
            if (card.Zone == CardZone.Equipped)
                _deck.TryMove(cardId, CardZone.InBackpack, fromOwner, reason);
            return _deck.TryMove(cardId, CardZone.InBackpack, toOwner, reason);
        }
    }
}
