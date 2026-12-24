using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>State of the timed post-combat response.</summary>
    public enum PostCombatWindowState
    {
        Open,
        PostCombatLockedSingle,
        VictoryResolution
    }

    /// <summary>The disposition of a normal submission to the contention window.</summary>
    public enum PostCombatSubmission
    {
        Contending,
        IllegalCard,
        TooLate,
        Closed
    }

    /// <summary>Applies the one-card lock using authoritative arrival times and measured RTT.</summary>
    public sealed class PostCombatWindowArbiter
    {
        public const int DefaultWindowMs = 20000;
        public const int DefaultContentionMs = 150;

        private readonly CardDeckEngine _deck;
        private readonly CardPlayLegalityValidator _validator;
        private readonly SeededRng _tieRng;
        private readonly long _startMs;
        private readonly int _windowMs;
        private readonly int _contentionMs;
        private readonly long _flightDeadlineMs;
        private readonly List<Candidate> _candidates = new List<Candidate>(6);
        private readonly List<Candidate> _best = new List<Candidate>(6);
        private long _contentionDeadlineMs;

        public PostCombatWindowArbiter(CardDeckEngine deck, CardPlayLegalityValidator validator, SeededRng tieRng,
            long startMs, int windowMs = DefaultWindowMs, int contentionMs = DefaultContentionMs)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            _tieRng = tieRng ?? throw new ArgumentNullException(nameof(tieRng));
            if (startMs < 0)
                throw new ArgumentOutOfRangeException(nameof(startMs));
            if (windowMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(windowMs));
            if (contentionMs < 0)
                throw new ArgumentOutOfRangeException(nameof(contentionMs));
            _startMs = startMs;
            _windowMs = windowMs;
            _contentionMs = contentionMs;
            _flightDeadlineMs = checked(startMs + windowMs + contentionMs);
            _contentionDeadlineMs = _flightDeadlineMs;
        }

        public PostCombatWindowState State { get; private set; }
        public CardInstanceId? AcceptedCardId { get; private set; }
        public int AcceptedCardCount => AcceptedCardId.HasValue ? 1 : 0;

        /// <summary>Discards uncommitted contention without extending the original window.</summary>
        public void CancelPendingContention()
        {
            if (State != PostCombatWindowState.Open) return;
            _candidates.Clear();
            _best.Clear();
            _contentionDeadlineMs = _flightDeadlineMs;
        }

        /// <summary>The display window stops at zero even while the server awaits in-flight packets.</summary>
        public long GetRemainingMs(long nowMs)
        {
            if (State != PostCombatWindowState.Open)
                return 0;
            return nowMs <= _startMs ? _windowMs : Math.Max(0, _startMs + _windowMs - nowMs);
        }

        /// <summary>Submits a legal candidate before the server advances the clock at that timestamp.</summary>
        public PostCombatSubmission TrySubmit(CardInstanceId cardId, in CardPlayContext context,
            long arrivalMs, double measuredRttMs)
        {
            if (State != PostCombatWindowState.Open)
                return PostCombatSubmission.Closed;
            if (arrivalMs < _startMs || arrivalMs > _contentionDeadlineMs || measuredRttMs < 0 ||
                double.IsNaN(measuredRttMs) || double.IsInfinity(measuredRttMs))
                return PostCombatSubmission.TooLate;
            if (context.Window != CardPlayWindow.PostCombatWindow8s ||
                !_deck.TryGetCard(cardId, out CardInstance card) || card.Zone != CardZone.InHand ||
                card.Definition.TimingWindow != CardTimingWindow.PostCombatWindow ||
                _validator.Validate(card, in context) != CardPlayRejection.None)
                return PostCombatSubmission.IllegalCard;

            double reactionMs = CompensatedReactionMilliseconds(arrivalMs - _startMs, measuredRttMs, _contentionMs, _windowMs);
            if (reactionMs >= _windowMs)
                return PostCombatSubmission.TooLate;

            if (_candidates.Count == 0)
                _contentionDeadlineMs = arrivalMs + Math.Min(_contentionMs, _flightDeadlineMs - arrivalMs);
            StoreBestCandidate(new Candidate(context.ActorId, cardId, reactionMs));
            return PostCombatSubmission.Contending;
        }

        public static double CompensatedReactionMilliseconds(long arrivalOffsetMs, double measuredRttMs,
            int contentionMs = DefaultContentionMs, int windowMs = DefaultWindowMs)
        {
            if (arrivalOffsetMs < 0 || measuredRttMs < 0 || double.IsNaN(measuredRttMs) ||
                double.IsInfinity(measuredRttMs) || contentionMs < 0 || windowMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(arrivalOffsetMs));
            return Math.Min(windowMs, Math.Max(0, arrivalOffsetMs - Math.Min(measuredRttMs * 0.5, contentionMs)));
        }

        /// <summary>Closes an elapsed group, taking only its earliest eligible card out of hand.</summary>
        public PostCombatWindowState Advance(long nowMs)
        {
            if (State != PostCombatWindowState.Open || nowMs < _contentionDeadlineMs)
                return State;

            if (TrySelectWinner())
            {
                State = PostCombatWindowState.PostCombatLockedSingle;
            }
            else if (nowMs >= _flightDeadlineMs)
            {
                State = PostCombatWindowState.VictoryResolution;
            }
            else
            {
                _contentionDeadlineMs = _flightDeadlineMs;
            }

            _candidates.Clear();
            _best.Clear();
            return State;
        }

        /// <summary>Cancels the accepted curse with a legal Wishing Ring and leaves the one-card limit spent.</summary>
        public bool TryCancelAcceptedCurse(CardInstanceId ringId, in CardPlayContext context)
        {
            if (State != PostCombatWindowState.PostCombatLockedSingle ||
                context.Window != CardPlayWindow.PostCombatLockedSingle ||
                !_deck.TryGetCard(ringId, out CardInstance ring) ||
                ring.Definition.TimingWindow != CardTimingWindow.AnytimeCurseCancel ||
                _validator.Validate(ring, in context) != CardPlayRejection.None ||
                !_deck.TryGetCard(AcceptedCardId.Value, out CardInstance curse) ||
                curse.Definition.Category != CardCategory.Curse || curse.Zone != CardZone.Resolving)
                return false;
            if (!_deck.TryMove(ringId, CardZone.InDiscard, null) || !_deck.TryMove(curse.Id, CardZone.InDiscard, null))
                return false;
            return FinishLockedCard();
        }

        /// <summary>Resolves an Annihilation during the window and closes a cancelled winning card.</summary>
        public ExileCancelResult TryExile(ExileCancelResolver resolver, CardInstanceId cancelId, CardInstanceId targetId,
            in CardPlayContext context)
        {
            if (resolver == null)
                throw new ArgumentNullException(nameof(resolver));
            bool open = State == PostCombatWindowState.Open && context.Window == CardPlayWindow.PostCombatWindow8s;
            bool locked = State == PostCombatWindowState.PostCombatLockedSingle &&
                context.Window == CardPlayWindow.PostCombatLockedSingle;
            if (!open && !locked)
                return default;
            ExileCancelResult result = resolver.TryResolve(cancelId, targetId, in context);
            if (result.Applied && locked && AcceptedCardId == targetId)
                FinishLockedCard();
            return result;
        }

        /// <summary>Advances after the accepted card resolves, without opening a second slot.</summary>
        public bool FinishLockedCard()
        {
            if (State != PostCombatWindowState.PostCombatLockedSingle)
                return false;
            State = PostCombatWindowState.VictoryResolution;
            return true;
        }

        private bool TrySelectWinner()
        {
            double bestReactionMs = double.PositiveInfinity;
            foreach (Candidate contender in _candidates)
            {
                if (contender.ReactionMs > bestReactionMs ||
                    !_deck.TryGetCard(contender.CardId, out CardInstance card) ||
                    card.Zone != CardZone.InHand || card.OwnerId != contender.ActorId)
                    continue;
                if (contender.ReactionMs < bestReactionMs)
                {
                    bestReactionMs = contender.ReactionMs;
                    _best.Clear();
                }
                _best.Add(contender);
            }

            if (_best.Count == 0)
                return false;
            Candidate winner = _best[_best.Count == 1 ? 0 : _tieRng.NextInt(_best.Count)];
            if (!_deck.TryMove(winner.CardId, CardZone.Resolving, winner.ActorId))
                return false;
            AcceptedCardId = winner.CardId;
            return true;
        }

        private void StoreBestCandidate(Candidate candidate)
        {
            for (int index = 0; index < _candidates.Count; index++)
            {
                if (_candidates[index].ActorId != candidate.ActorId)
                    continue;
                if (candidate.ReactionMs < _candidates[index].ReactionMs)
                    _candidates[index] = candidate;
                return;
            }
            _candidates.Add(candidate);
        }

        private readonly struct Candidate
        {
            public Candidate(PlayerId actorId, CardInstanceId cardId, double reactionMs)
            {
                ActorId = actorId;
                CardId = cardId;
                ReactionMs = reactionMs;
            }

            public PlayerId ActorId { get; }
            public CardInstanceId CardId { get; }
            public double ReactionMs { get; }
        }
    }
}
