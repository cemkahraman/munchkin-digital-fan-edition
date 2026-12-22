using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    [Flags]
    public enum TurnPauseReason { None = 0, Reconnect = 1, MandatoryChoice = 2 }

    /// <summary>Combines independent pause reasons without losing the underlying turn phase.</summary>
    public sealed class TurnPauseController
    {
        private readonly TurnStateMachine _turn;
        public TurnPauseController(TurnStateMachine turn) =>
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));

        public TurnPauseReason Reasons { get; private set; }
        public bool IsPaused => Reasons != TurnPauseReason.None;

        public bool Set(TurnPauseReason reason, bool enabled)
        {
            if (reason != TurnPauseReason.Reconnect && reason != TurnPauseReason.MandatoryChoice)
                throw new ArgumentOutOfRangeException(nameof(reason));
            TurnPauseReason next = enabled ? Reasons | reason : Reasons & ~reason;
            if (next == Reasons)
                return false;
            if (!IsPaused && !_turn.TryPause())
                return false;
            if (next == TurnPauseReason.None && !_turn.TryResume())
                return false;
            Reasons = next;
            return true;
        }
    }
}
