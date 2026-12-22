using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    /// <summary>Emits one completed-turn event after all turn-end blockers have cleared.</summary>
    public sealed class TurnEndAutosaveTrigger
    {
        private readonly ITurnStateMachine _turn;
        private readonly IDomainEventBus _events;
        private int _lastCompleted;

        public TurnEndAutosaveTrigger(ITurnStateMachine turn, IDomainEventBus events)
        {
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public bool TryComplete(bool hasCombat, bool hasTimer, bool isPaused)
        {
            if (_turn.Phase != TurnPhase.TurnEndAutosave || hasCombat || hasTimer || isPaused ||
                _turn.TurnNumber <= _lastCompleted)
                return false;
            _lastCompleted = _turn.TurnNumber;
            _events.Publish(new OnTurnCompleted(_turn.TurnNumber, _turn.ActivePlayer));
            return true;
        }
    }
}
