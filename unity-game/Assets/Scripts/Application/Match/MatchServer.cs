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
            turn.Initialize(matchSeed, Lobby.Seats.Select(seat => seat.Id).ToArray(), waitForPreparation: true);
            _characters = characters;
            _deck = deck;
            _turn = turn;
            _peek = new PrivateDeckPeekService(deck);
            _cardResolution = new CardResolutionQueue(deck, new CardPlayLegalityValidator(), _events);
            InitializeDeath(deck, turn, matchSeed);
            InitializeSession(matchSeed, catalog);
            Lobby.Start();
            ProcessAutoHoards();
            return true;
        }

        /// <summary>Applies card bonus rules using the server calendar for date conditions.</summary>
        public int CalculateCardBonus(CardDefinition definition, in CardBonusIdentity identity,
            bool ignoreRestrictions = false, bool hasCursedThingy = false, int attachedEnhancerBonus = 0) =>
            CardBonusCalculator.Calculate(definition, in identity, ignoreRestrictions, hasCursedThingy,
                attachedEnhancerBonus, _calendar.UtcNow.DayOfWeek);

        /// <summary>Commits an owned map from hand and opens its private preview.</summary>
        public bool TryOpenMapPreview(PlayerId requester, CardInstanceId map) =>
            TryPlayMap(requester, map);

        /// <summary>Applies the active map player's confirmed top-first order.</summary>
        public bool TryApplyMapOrder(PlayerId requester, IReadOnlyList<CardInstanceId> order) =>
            TryConfirmMapOrder(requester, order);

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
                        _cheats?.IsCheated(card.Id) == true, _hirelings?.IsCarried(card.Id) == true,
                        GetAttachedHostId(card.Id)))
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
                return new ClientSeatState(id, seat.Name, seat.IsBot,
                    _characters != null && _characters.TryGetValue(id, out var character)
                        ? (character.Gender == "female" ? (int)LobbyGender.Female : (int)LobbyGender.Male)
                        : (int)seat.Gender, _turn?.UnpausedPhase == TurnPhase.CharacterPreparation ? _preparationReady.Contains(id) : seat.IsReady,
                    GetPlayerLevel(id) ?? 1, GetTotalGearBonus(id), IsAwaitingRespawn(id),
                    _handoff == null ? (int)(seat.IsBot ? SeatControl.PermanentBot : SeatControl.ConnectedHuman) : (int)_handoff.GetControl(id),
                    seat.Avatar, GetActiveCurses(id), CanUseHalflingSale(id), HasReconnectVote(id));
            });
            return new ClientMatchState(view, seats, CurrentTurnPhase ?? TurnPhase.MatchInit,
                _turn?.UnpausedPhase == TurnPhase.CharacterPreparation ? null : ActiveTurnPlayer,
                CurrentTurnNumber, ReactionRemainingMilliseconds, EscapeRemainingMilliseconds,
                CurrentTurnPhase == TurnPhase.Charity && ActiveTurnPlayer == recipient
                    ? CharityPhaseResolver.CountExcess(_deck.Cards, recipient, _characters[recipient].IsDwarf) : 0,
                _combat, CreatePublicPiles(), ActionNotice, _deck == null ? null : CreateMovements(view),
                _pendingTrade != null && (recipient == _pendingTrade.From || recipient == _pendingTrade.To) ? _pendingTrade : null,
                CreateTradeSessionState(recipient), CreateTradeDeliveries(recipient),
                CreatePendingTreasureDrawState(), CreatePendingOrcCurseState(recipient),
                _deathLooting?.CurrentPicker, _deathLooting?.CurrentVictim,
                _pendingExtraSplit, _pendingThiefRoll, CreatePendingGenerosityState());
        }

        private CardInstanceId? GetAttachedHostId(CardInstanceId cardId)
        {
            if (_enhancers != null && _enhancers.TryGetHost(cardId, out CardInstanceId enhHost))
                return enhHost;
            if (_cheats != null && _cheats.TryGetTargetItem(cardId, out CardInstanceId cheatHost))
                return cheatHost;
            if (_hirelings != null && _hirelings.TryGetCarriedItemByHireling(cardId, out CardInstanceId carriedItem))
                return carriedItem;
            return null;
        }

        public bool TryApplyCommand(PlayerId sender, MatchCommand command)
        {
            if (command == null || !Lobby.Seats.Any(seat => seat.Id == sender && !seat.IsBot))
                return false;
            if (_handoff != null && _handoff.GetControl(sender) != SeatControl.ConnectedHuman)
                return false;
            bool result = ApplySeatCommand(sender, command);
            ProcessAutoHoards();
            return result;
        }

        private bool ApplySeatCommand(PlayerId sender, MatchCommand command)
        {
            if (_turn?.UnpausedPhase == TurnPhase.CharacterPreparation && !AllowsPreparationCommand(command))
                return false;
            if (IsTreasureDrawPending && command.Kind is not (MatchCommandKind.ResolveTreasureDraw or
                MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote)) return false;
            if (IsOrcCursePending && command.Kind is not (MatchCommandKind.ResolveOrcCurse or MatchCommandKind.PlaySpecialCard or
                MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote)) return false;
            if (IsGenerosityPending && command.Kind is not (MatchCommandKind.ResolveGenerosity or
                MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote)) return false;
            if (_pendingExtraSplit != null && command.Kind is not (MatchCommandKind.ProposeExtraTreasureSplit or MatchCommandKind.RespondExtraTreasureSplit or
                MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote)) return false;
            if (_pendingThiefRoll != null && command.Kind is not (MatchCommandKind.ResolveThiefRoll or
                MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote)) return false;
            if (IsMapDecisionPending && command.Kind is not (MatchCommandKind.ApplyMapOrder or
                MatchCommandKind.CancelMapOrder or MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote)) return false;
            switch (command.Kind)
            {
                case MatchCommandKind.SetProfile:
                    return Enum.IsDefined(typeof(LobbyGender), command.Value) &&
                        Lobby.TrySetProfile(sender, command.Text, (LobbyGender)command.Value);
                case MatchCommandKind.SetAvatar: return Lobby.TrySetAvatar(sender, command.Value);
                case MatchCommandKind.SetReady:
                    return command.Value is 0 or 1 && (_turn?.UnpausedPhase == TurnPhase.CharacterPreparation
                        ? TrySetPreparationReady(sender, command.Value == 1)
                        : Lobby.TrySetReady(sender, command.Value == 1));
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
                case MatchCommandKind.SellItems: return TrySellItems(sender, command.Cards.Select(c => c.Card).ToArray(), command.OtherCard);
                case MatchCommandKind.PlayCurse: return command.Target.HasValue && TryPlayCurse(sender, command.Card, command.Target.Value, command.OtherCard);
                case MatchCommandKind.UseClassAbility:
                    return Enum.IsDefined(typeof(ClassAbilityKind), (byte)command.Value) &&
                        TryUseClassAbility(sender, (ClassAbilityKind)command.Value, command.Card, command.Target, command.OtherCard);
                case MatchCommandKind.OpenMapPreview: return TryPlayMap(sender, command.Card);
                case MatchCommandKind.ApplyMapOrder: return TryConfirmMapOrder(sender, command.Cards.Select(c => c.Card).ToArray());
                case MatchCommandKind.CancelMapOrder: return TryCancelMapOrder(sender);
                case MatchCommandKind.ResolveTreasureDraw:
                    return TryResolveTreasureDraw(sender, command.Card, command.Value);
                case MatchCommandKind.ResolveOrcCurse:
                    return command.Value is 0 or 1 && command.Seed <= int.MaxValue &&
                        TryResolveOrcCurse(sender, command.Value == 1, (int)command.Seed);
                case MatchCommandKind.ResolveGenerosity:
                    if (command.Seed > int.MaxValue) return false;
                    if (command.Value == 1)
                    {
                        if (string.IsNullOrWhiteSpace(command.Text)) return false;
                        var parts = command.Text.Split(',');
                        var ordered = new System.Collections.Generic.List<PlayerId>(parts.Length);
                        for (int i = 0; i < parts.Length; i++)
                        {
                            if (!int.TryParse(parts[i], out int rawId) || rawId <= 0) return false;
                            ordered.Add(new PlayerId(rawId));
                        }
                        return TryConfirmGenerosityOrder(sender, ordered, (int)command.Seed);
                    }
                    return command.Target.HasValue &&
                        TryResolveGenerosity(sender, command.Card, command.Target.Value, (int)command.Seed);
                case MatchCommandKind.BeginTrade:
                    return command.Target.HasValue && TryBeginTrade(sender, command.Target.Value);
                case MatchCommandKind.UpdateTradeOffer:
                    return TryUpdateTradeOffer(sender, command.Value, command.Cards.Select(c => c.Card).ToArray());
                case MatchCommandKind.ConfirmTrade: return TryConfirmTrade(sender, command.Value);
                case MatchCommandKind.RejectTrade: return TryRejectTrade(sender, command.Value);
                case MatchCommandKind.CancelTrade: return TryCancelTrade(sender);
                case MatchCommandKind.ProposeTrade:
                    return command.Target.HasValue && TryProposeTrade(sender, command.Target.Value, command.Card, command.OtherCard);
                case MatchCommandKind.RespondTrade:
                    return TryRespondTrade(sender, command.Value == 1);
                case MatchCommandKind.ResolveDoor: return TryResolveRevealedDoor(sender, command.Card);
                case MatchCommandKind.ProposeExtraTreasureSplit:
                    return TryProposeExtraTreasureSplit(sender, command.Value, (int)command.Seed);
                case MatchCommandKind.RespondExtraTreasureSplit:
                    return TryRespondExtraTreasureSplit(sender, command.Value == 1, (int)command.Seed);
                case MatchCommandKind.ResolveThiefRoll:
                    return TryResolveThiefRoll(sender, command.Card, command.Value, (int)command.Seed);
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

    }
}
