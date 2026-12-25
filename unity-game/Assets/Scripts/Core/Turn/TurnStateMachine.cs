using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    /// <summary>Authoritative read-only view of the active turn.</summary>
    public interface ITurnStateMachine
    {
        TurnPhase Phase { get; }
        PlayerId ActivePlayer { get; }
        int ActiveSeatIndex { get; }
        int TurnNumber { get; }
    }

    /// <summary>Runs the five-phase turn and its card, combat, death and turn-end subflows.</summary>
    public sealed class TurnStateMachine : ITurnStateMachine
    {
        private readonly CardDeckEngine _deck;
        private readonly IDomainEventBus _events;
        private PlayerId[] _seats = Array.Empty<PlayerId>();
        private bool _initializing;
        private bool _updating;
        private TurnPhase _suspendedPhase;

        public TurnPhase UnpausedPhase => Phase == TurnPhase.TurnPaused ? _suspendedPhase : Phase;

        public bool TryPause()
        {
            if (_updating || _seats.Length == 0 || Phase is TurnPhase.TurnPaused or TurnPhase.MatchWon)
                return false;
            _suspendedPhase = Phase;
            Phase = TurnPhase.TurnPaused;
            return true;
        }

        public bool TryResume()
        {
            if (_updating || Phase != TurnPhase.TurnPaused)
                return false;
            Phase = _suspendedPhase;
            return true;
        }

        /// <summary>Restores a validated completed-turn snapshot without dealing or replaying events.</summary>
        public void RestoreCompletedTurn(IReadOnlyList<PlayerId> seats, int activeSeat, int turnNumber)
        {
            if (_seats.Length != 0 || seats == null || seats.Count < 3 || seats.Count > 6 ||
                activeSeat < 0 || activeSeat >= seats.Count || turnNumber < 1)
                throw new ArgumentException("Invalid completed turn.");
            _seats = new PlayerId[seats.Count];
            for (int i = 0; i < seats.Count; i++)
                _seats[i] = seats[i];
            if (new HashSet<PlayerId>(_seats).Count != _seats.Length)
                throw new ArgumentException("Duplicate seats.");
            ActiveSeatIndex = activeSeat;
            TurnNumber = turnNumber;
            Phase = TurnPhase.TurnEndAutosave;
        }

        public TurnStateMachine(CardDeckEngine deck, IDomainEventBus events)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public TurnPhase Phase { get; private set; }
        public PlayerId ActivePlayer => _seats[ActiveSeatIndex];
        public int ActiveSeatIndex { get; private set; }
        public int TurnNumber { get; private set; }

        /// <summary>Deals both decks once and starts the first turn from the independent turn seed.</summary>
        public void Initialize(ulong matchSeed, IReadOnlyList<PlayerId> seats, bool waitForPreparation = false)
        {
            if (_initializing || _seats.Length != 0)
                throw new InvalidOperationException("The turn engine has already been initialized.");
            if (seats == null)
                throw new ArgumentNullException(nameof(seats));

            int firstSeat = TurnSeatOrder.StartingSeat(matchSeed, seats.Count);
            var seatsCopy = new PlayerId[seats.Count];
            for (int i = 0; i < seatsCopy.Length; i++)
                seatsCopy[i] = seats[i];

            _initializing = true;
            try
            {
                _deck.DealInitialHands(seatsCopy);
                _seats = seatsCopy;
                ActiveSeatIndex = firstSeat;
                TurnNumber = 1;
                Transition(waitForPreparation ? TurnPhase.CharacterPreparation : TurnPhase.StartOfTurnPrep);
            }
            finally
            {
                _initializing = false;
            }
        }

        public bool TryFinishCharacterPreparation() =>
            Phase == TurnPhase.CharacterPreparation && Transition(TurnPhase.StartOfTurnPrep);

        /// <summary>Reveals one Door card. A revealed monster enters combat immediately.</summary>
        public bool TryKickOpenTheDoor(PlayerId requester, out CardInstance revealed)
        {
            revealed = null;
            if (!CanAct(requester, TurnPhase.StartOfTurnPrep))
                return false;

            Transition(TurnPhase.KickOpenTheDoor);
            if (!_deck.TryRevealDoor(out revealed))
                return TryFinishDoorResolution();
            if (revealed.Definition.Category != CardCategory.Monster)
                return true;

            if (!_deck.TryMove(revealed.Id, CardZone.InCombat, null))
                throw new InvalidOperationException("A revealed monster could not enter combat.");
            return Transition(TurnPhase.CombatSubflow);
        }

        /// <summary>Completes a non-monster Door resolution after any immediate effects.</summary>
        public bool TryFinishDoorResolution() => Transition(TurnPhase.LookForTroubleOrLootTheRoom);

        /// <summary>Plays an active player's hand monster in the optional combat branch.</summary>
        public bool TryLookForTrouble(PlayerId requester, CardInstanceId monsterId)
        {
            if (!CanAct(requester, TurnPhase.LookForTroubleOrLootTheRoom) ||
                !_deck.TryGetCard(monsterId, out CardInstance monster) ||
                monster.Zone != CardZone.InHand || monster.OwnerId != requester ||
                monster.Definition.Category != CardCategory.Monster)
                return false;

            return _deck.TryMove(monsterId, CardZone.InCombat, requester) && Transition(TurnPhase.CombatSubflow);
        }

        /// <summary>Draws one face-down Door in the optional non-combat branch.</summary>
        public bool TryLootTheRoom(PlayerId requester)
        {
            if (!CanAct(requester, TurnPhase.LookForTroubleOrLootTheRoom))
                return false;

            _deck.Draw(CardDeckType.Door, requester, 1);
            return Transition(TurnPhase.PostActionAndTradeGate);
        }

        /// <summary>Cleric Resurrection: kicks open the top card of the Door discard pile.</summary>
        public bool TryKickOpenTheDoorFromDiscard(PlayerId requester, CardInstance topDiscard)
        {
            if (!CanAct(requester, TurnPhase.StartOfTurnPrep) || topDiscard == null ||
                topDiscard.Zone != CardZone.InDiscard || topDiscard.Definition.DeckType != CardDeckType.Door)
                return false;

            Transition(TurnPhase.KickOpenTheDoor);
            if (topDiscard.Definition.Category == CardCategory.Monster)
            {
                if (!_deck.TryMove(topDiscard.Id, CardZone.InCombat, null))
                    return false;
                return Transition(TurnPhase.CombatSubflow);
            }
            return _deck.TryMove(topDiscard.Id, CardZone.RevealedOnTable, null);
        }

        /// <summary>Cleric Resurrection: loots the room by taking the top Door discard card into hand.</summary>
        public bool TryLootTheRoomFromDiscard(PlayerId requester, CardInstance topDiscard)
        {
            if (!CanAct(requester, TurnPhase.LookForTroubleOrLootTheRoom) || topDiscard == null ||
                topDiscard.Zone != CardZone.InDiscard || topDiscard.Definition.DeckType != CardDeckType.Door)
                return false;

            return _deck.TryMove(topDiscard.Id, CardZone.InHand, requester) &&
                Transition(TurnPhase.PostActionAndTradeGate);
        }

        /// <summary>Finishes combat directly at the post-action gate.</summary>
        public bool TryFinishCombat() =>
            Phase == TurnPhase.CombatSubflow && Transition(TurnPhase.PostActionAndTradeGate);

        /// <summary>Returns to LookForTrouble/LootTheRoom when a kick-door monster did not pursue.</summary>
        public bool TryReturnToLootOrTroubleFromCombat() =>
            Phase == TurnPhase.CombatSubflow && Transition(TurnPhase.LookForTroubleOrLootTheRoom);

        /// <summary>Opens the death-looting subflow during combat.</summary>
        public bool TryBeginDeathLooting() => Transition(TurnPhase.DeathLooting);

        /// <summary>Routes past Charity when the active player died.</summary>
        public bool TryFinishDeathLooting(bool activePlayerDied) =>
            (Phase is TurnPhase.CombatSubflow or TurnPhase.DeathLooting) &&
            Transition(activePlayerDied ? TurnPhase.TurnEndAutosave : TurnPhase.PostActionAndTradeGate);

        /// <summary>Accepts a turn-end request only after the server confirms delivery obligations.</summary>
        public bool TryBeginCharity(PlayerId requester, int pendingDeliveries, bool isDwarf)
        {
            if (!CanAct(requester, TurnPhase.PostActionAndTradeGate))
                return false;
            if (!TradeDeliveryGate.AllowsCharity(pendingDeliveries))
            {
                _events.Publish(new TradeDeliveryBlockedEvent(requester, pendingDeliveries));
                return false;
            }

            Transition(TurnPhase.Charity);
            TryFinishCharity(requester, isDwarf);
            return true;
        }

        /// <summary>Closes Charity only if the current hand satisfies the player's current limit.</summary>
        public bool TryFinishCharity(PlayerId requester, bool isDwarf) =>
            CanAct(requester, TurnPhase.Charity) &&
            CharityPhaseResolver.CountExcess(_deck.Cards, requester, isDwarf) == 0 &&
            Transition(TurnPhase.TurnEndAutosave);

        /// <summary>Advances clockwise after the authoritative turn-end work finishes.</summary>
        public bool TryAdvanceTurn()
        {
            if (Phase != TurnPhase.TurnEndAutosave || _updating)
                return false;

            int nextTurn = checked(TurnNumber + 1);
            ActiveSeatIndex = TurnSeatOrder.NextSeat(ActiveSeatIndex, _seats.Length);
            TurnNumber = nextTurn;
            return Transition(TurnPhase.StartOfTurnPrep);
        }

        /// <summary>Ends the match for a verified combat or Door-resolution victory.</summary>
        public bool TryDeclareVictory(VictoryResult result) =>
            result.Outcome != WinConditionOutcome.Ongoing && Transition(TurnPhase.MatchWon);

        private bool CanAct(PlayerId requester, TurnPhase phase) =>
            !_updating && Phase == phase && ActivePlayer == requester;

        private bool Transition(TurnPhase phase)
        {
            if (_updating || _seats.Length == 0 || !TurnPhaseTransitionTable.Allows(Phase, phase))
                return false;

            TurnPhase previous = Phase;
            Phase = phase;
            _updating = true;
            try
            {
                _events.Publish(new TurnPhaseChangedEvent(previous, phase, ActivePlayer, TurnNumber));
            }
            finally
            {
                _updating = false;
            }
            return true;
        }
    }
}
