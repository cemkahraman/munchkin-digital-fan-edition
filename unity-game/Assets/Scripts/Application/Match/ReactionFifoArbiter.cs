using System;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Uses server arrival time and the existing card arbiter for reaction contention.</summary>
    public sealed class ReactionFifoArbiter
    {
        private readonly CardDeckEngine _deck;
        private readonly IMonotonicClock _clock;
        private readonly SeededRng _ties;
        private PostCombatWindowArbiter _window;
        private long _started;
        private long _pausedRemaining;
        private long _elapsedBeforeStart;
        private long _pausedElapsed;

        public ReactionFifoArbiter(CardDeckEngine deck, IMonotonicClock clock, SeededRng ties)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _ties = ties ?? throw new ArgumentNullException(nameof(ties));
            Restart();
        }

        public bool IsPaused { get; private set; }
        public int Generation { get; private set; }
        public PostCombatWindowState State => _window.State;
        public CardInstanceId? AcceptedCardId => _window.AcceptedCardId;
        public long RemainingMilliseconds => IsPaused ? _pausedRemaining : _window.GetRemainingMs(ArrivalMilliseconds);
        public long ArrivalMilliseconds => _elapsedBeforeStart + (long)Math.Max(0, _clock.ElapsedMillisecondsSince(_started));

        public PostCombatSubmission Submit(CardInstanceId card, in CardPlayContext context, double measuredRttMs,
            bool isLocalHost = false) => SubmitAt(card, in context, ArrivalMilliseconds, measuredRttMs, isLocalHost);

        internal PostCombatSubmission SubmitAt(CardInstanceId card, in CardPlayContext context, long arrival,
            double measuredRttMs, bool isLocalHost) => IsPaused ? PostCombatSubmission.Closed :
            _window.TrySubmit(card, in context, arrival, isLocalHost ? 0 : measuredRttMs);

        public PostCombatWindowState Advance() => IsPaused ? State : _window.Advance(ArrivalMilliseconds);

        public bool FinishLockedCard() => !IsPaused && _window.FinishLockedCard();

        public void Pause(bool cancelPendingContention = false)
        {
            if (cancelPendingContention) _window.CancelPendingContention();
            if (IsPaused)
                return;
            _pausedRemaining = RemainingMilliseconds;
            _pausedElapsed = ArrivalMilliseconds;
            Generation++;
            IsPaused = true;
        }

        public void Resume(bool restartWindow = true)
        {
            if (!IsPaused)
                return;
            if (State == PostCombatWindowState.Open && restartWindow)
                Restart();
            else
            {
                _started = _clock.CurrentTicks;
                _elapsedBeforeStart = _pausedElapsed;
            }
            IsPaused = false;
        }

        private void Restart()
        {
            Generation++;
            _started = _clock.CurrentTicks;
            _elapsedBeforeStart = 0;
            _window = new PostCombatWindowArbiter(_deck, new CardPlayLegalityValidator(), _ties, 0);
        }
    }
}
