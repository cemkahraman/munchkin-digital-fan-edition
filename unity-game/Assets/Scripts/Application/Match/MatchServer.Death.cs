using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer : System.IDisposable
    {
        private DeathLootingResolver _deathLooting;
        private PlayerRespawnService _respawn;
        private HirelingController _hirelings;
        private CheatAttachmentService _cheats;
        private ExileCancelResolver _exileCancel;
        private EventSubscription _respawnSubscription;

        private void InitializeDeath(CardDeckEngine deck, TurnStateMachine turn, ulong matchSeed)
        {
            _hirelings = new HirelingController(deck, _events);
            _cheats = new CheatAttachmentService(deck, _events, _hirelings);
            _exileCancel = new ExileCancelResolver(deck, new CardPlayLegalityValidator());
            _respawn = new PlayerRespawnService(deck);
            _deathLooting = new DeathLootingResolver(deck, _events, turn, _respawn, matchSeed, PrepareDeathGear);
            _respawnSubscription = _events.Subscribe<TurnPhaseChangedEvent>(OnTurnPhaseChanged);
            InitializeCharacterActions(deck);
        }

        /// <summary>Starts the death flow from a server-side combat resolution.</summary>
        public bool TryResolveCombatDeaths(IReadOnlyList<DeathLootCasualty> casualties)
        {
            if (_deathLooting == null || _turn.Phase != TurnPhase.CombatSubflow || IsCombatChoicePending)
                return false;

            var seats = _characters.Values.Select(character => new DeathLootSeat(character.Id, character.Level)).ToArray();
            return _deathLooting.TryBegin(casualties, seats);
        }

        /// <summary>Accepts the authenticated player's loot choice when that player is next.</summary>
        public bool TryTakeDeathLoot(PlayerId requester, CardInstanceId card) =>
            RecordAcceptedAction(requester, _deathLooting != null && CanControlSeat(requester) && _deathLooting.TryTake(requester, card));

        /// <summary>Gives the pending loot choice to the current authenticated picker only.</summary>
        public IReadOnlyList<CardInstanceId> GetDeathLootChoices(PlayerId requester) =>
            _deathLooting?.CurrentPicker == requester ? _deathLooting.LootPool : System.Array.Empty<CardInstanceId>();

        /// <summary>Reports whether an authoritative seat is waiting to respawn.</summary>
        public bool IsAwaitingRespawn(PlayerId player) => _respawn?.IsDead(player) == true;

        /// <summary>Cancels a revealed Door card and routes the interrupted turn.</summary>
        public ExileCancelResult TryExileRevealedCard(PlayerId requester, CardInstanceId cancelCard, CardInstanceId target)
        {
            if (_turn == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                !_deck.TryGetCard(target, out CardInstance targetCard))
                return default;

            bool cancelsDoor = _turn.Phase == TurnPhase.KickOpenTheDoor && _revealedDoor == target &&
                targetCard.Zone is (CardZone.RevealedOnTable or CardZone.Resolving);
            bool cancelsMonster = _turn.Phase == TurnPhase.CombatSubflow && !IsCombatChoicePending &&
                targetCard.Zone == CardZone.InCombat && targetCard.Definition.Category == CardCategory.Monster;
            bool exilesInPlay = _deck.TryGetCard(cancelCard, out CardInstance cCard) &&
                cCard.OwnerId == requester && cCard.Zone == CardZone.InHand &&
                cCard.Definition.SpecialHandlerId == "annihilation_exile_or_cancel" &&
                targetCard.Zone is (CardZone.Equipped or CardZone.InBackpack or CardZone.InCombat);
            if (!cancelsDoor && !cancelsMonster && !exilesInPlay)
                return default;

            if (exilesInPlay && !cancelsDoor && !cancelsMonster)
            {
                if (!_deck.TryMove(cancelCard, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return default;
                _deck.TryMove(target, CardZone.ExiledFromMatch, null, CardZoneChangeReason.VoluntaryDiscard);
                ActionNotice = $"{SeatDisplayName(requester)} Yok Ol! ile {targetCard.Definition.TitleTr} kartını oyundan çıkardı!";
                if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null)
                {
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: ActionNotice);
                }
                RecordAcceptedAction(requester, true);
                return new ExileCancelResult(targetCard.Zone == CardZone.InCombat, 0);
            }

            var window = cancelsDoor ? CardPlayWindow.NormalTurnFifo : CardPlayWindow.ActiveCombatFifo;
            var context = new CardPlayContext(requester, _turn.ActivePlayer, window);
            ExileCancelResult result = _exileCancel.TryResolve(cancelCard, target, in context);
            RecordAcceptedAction(requester, result.Applied);
            if (result.Applied && cancelsDoor)
            {
                _revealedDoor = null;
                _turn.TryFinishDoorResolution();
            }
            else if (result.Applied && !HasOtherCombatMonster())
                _turn.TryFinishCombat();
            return result;
        }

        private bool HasOtherCombatMonster()
        {
            foreach (CardInstance card in _deck.Cards)
            {
                if (card.Zone == CardZone.InCombat && card.Definition.Category == CardCategory.Monster)
                    return true;
            }
            return false;
        }

        private void PrepareDeathGear(PlayerId player)
        {
            _cheats.ReleaseForDeath(player);
            _hirelings.ReleaseForDeath(player);
        }

        private void OnTurnPhaseChanged(in TurnPhaseChangedEvent change)
        {
            _respawn.TryRespawn(change.ActivePlayer, change.Phase, change.TurnNumber);
            OnTradePhaseChanged(change.Phase);
            if (change.Phase == TurnPhase.StartOfTurnPrep)
                ProcessTradeDeliveries(change.ActivePlayer);
            if (change.Phase == TurnPhase.CombatSubflow && change.PreviousPhase != TurnPhase.TurnPaused)
            {
                _combatClockStart = TimerTicks;
                _combatElapsedBeforePause = 0;
                _combatClockPaused = false;
            }
            foreach (CharacterState character in _characters.Values)
            {
                if (change.Phase == TurnPhase.CombatSubflow && change.PreviousPhase != TurnPhase.TurnPaused &&
                    character.Id == change.ActivePlayer)
                    character.EnterCombat();
                else if (change.PreviousPhase == TurnPhase.CombatSubflow && change.Phase != TurnPhase.TurnPaused &&
                    character.Id == change.ActivePlayer)
                    character.CleanupCombat();
            }
            if (change.Phase == TurnPhase.CombatSubflow && change.PreviousPhase != TurnPhase.TurnPaused)
                BeginSingleCombat();
            if ((change.PreviousPhase == TurnPhase.CombatSubflow &&
                 change.Phase != TurnPhase.DeathLooting && change.Phase != TurnPhase.TurnPaused) ||
                change.Phase is TurnPhase.PostActionAndTradeGate or TurnPhase.TurnEndAutosave)
            {
                _reactions = null;
                _escapeActive = false;
                foreach (CardInstance card in _deck.Cards.Where(card => card.Zone == CardZone.InCombat).ToArray())
                    _deck.TryMove(card.Id, CardZone.InDiscard, null);
            }
        }

        /// <summary>Releases listeners when the server session is discarded.</summary>
        public void Dispose()
        {
            _disposed = true;
            _respawnSubscription.Dispose();
            _movementSubscription.Dispose();
            _specialItems?.Dispose();
            _boomerangs?.Dispose();
            _curses?.Dispose();
            _enhancers?.Dispose();
            _cheats?.Dispose();
            _hirelings?.Dispose();
            _completionSubscription.Dispose();
        }
    }
}
