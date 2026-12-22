using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private readonly CommandQueue _commands = new CommandQueue();
        private readonly Dictionary<PlayerId, PostCombatSubmission> _submissions =
            new Dictionary<PlayerId, PostCombatSubmission>();
        private ReactionFifoArbiter _reactions;
        private SeededRng _reactionRandom;
        private HashSet<PlayerId> _winningSide;
        private int _victoryOwnerLevels;
        private int _victoryHelperLevels;
        private PlayerId? _victoryHelper;
        private bool _victoryForcedElf;

        public PostCombatWindowState? ReactionState => _reactions?.State;
        public CardInstanceId? AcceptedReactionCard => _reactions?.AcceptedCardId;
        public long ReactionRemainingMilliseconds => _reactions?.RemainingMilliseconds ?? 0;

        /// <summary>Server combat resolution opens contention before committing rewards or victory.</summary>
        public bool TryBeginCombatVictory(int ownerLevels, PlayerId? elfHelper = null,
            int helperLevels = 0, bool forcedElf = false)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || IsCombatChoicePending || _reactions != null ||
                _escapeActive || ownerLevels < 1 || helperLevels < 0 ||
                (elfHelper.HasValue && (!_characters.TryGetValue(elfHelper.Value, out var helper) ||
                    helper.Id == _turn.ActivePlayer || !helper.IsElf || IsAwaitingRespawn(helper.Id))) ||
                (forcedElf && !elfHelper.HasValue))
                return false;
            _victoryOwnerLevels = ownerLevels;
            _victoryHelperLevels = helperLevels;
            _victoryHelper = elfHelper;
            _victoryForcedElf = forcedElf;
            _winningSide = new HashSet<PlayerId> { _turn.ActivePlayer };
            if (elfHelper.HasValue)
                _winningSide.Add(elfHelper.Value);
            _submissions.Clear();
            _reactions = new ReactionFifoArbiter(_deck, _monotonicClock, _reactionRandom);
            return true;
        }

        /// <summary>Identity and measured RTT are supplied by the authenticated server transport boundary.</summary>
        public bool QueuePostCombatReaction(PlayerId sender, CardInstanceId card, double measuredRttMs,
            Func<bool> stillAuthenticated = null)
        {
            if (_combat?.Stage == CombatStage.VictoryWindow &&
                _deck.TryGetCard(_combat.Monster, out var activeMonster) &&
                Munchkin.Feature.Combat.SingleMonsterRules.Supports(activeMonster.Definition))
                return false;
            if (_reactions == null || _reactions.IsPaused || !_characters.ContainsKey(sender) ||
                !CanControlSeat(sender) || double.IsNaN(measuredRttMs) || double.IsInfinity(measuredRttMs) || measuredRttMs < 0)
                return false;
            ReactionFifoArbiter window = _reactions;
            int generation = window.Generation;
            long arrival = window.ArrivalMilliseconds;
            _commands.Enqueue(() =>
            {
                if (_reactions != window || window.Generation != generation || window.IsPaused || !CanControlSeat(sender) ||
                    stillAuthenticated?.Invoke() == false)
                    return;
                var context = new CardPlayContext(sender, _turn.ActivePlayer, CardPlayWindow.PostCombatWindow8s,
                    _characters[sender].Level, IsAwaitingRespawn(sender),
                    isCardLocked: _tradeObligations?.IsCardSoftLocked(card) == true,
                    isWinningCombatSide: _winningSide.Contains(sender));
                _submissions[sender] = window.SubmitAt(card, in context, arrival, measuredRttMs, sender == _organizer);
                RecordAcceptedAction(sender, _submissions[sender] == PostCombatSubmission.Contending);
            });
            return true;
        }

        public PostCombatSubmission? GetReactionSubmission(PlayerId sender) =>
            _submissions.TryGetValue(sender, out var result) ? result : (PostCombatSubmission?)null;

        public void DrainCommands() => _commands.Drain();
        public void EnqueueCommand(Action command) => _commands.Enqueue(command);

        public void AdvancePostCombatWindow()
        {
            _commands.Enqueue(() =>
            {
                if (_reactions == null || _reactions.IsPaused || IsCombatChoicePending)
                    return;
                if (_reactions.Advance() != PostCombatWindowState.VictoryResolution)
                    return;
                _reactions = null;
                ResolveCombatVictory(_victoryOwnerLevels, _victoryHelper, _victoryHelperLevels, _victoryForcedElf);
            });
            _commands.Drain();
        }

        /// <summary>Dispatches the sole accepted response through the existing card-effect event boundary.</summary>
        public void ResolveAcceptedReaction()
        {
            _commands.Enqueue(() =>
            {
                if (_reactions?.State != PostCombatWindowState.PostCombatLockedSingle || _reactions.IsPaused)
                    return;
                CardInstanceId id = _reactions.AcceptedCardId.Value;
                if (_deck.TryGetCard(id, out CardInstance card) && card.Zone == CardZone.Resolving)
                {
                    PlayerId actor = card.OwnerId.Value;
                    if (!_deck.TryMove(id, CardZone.InDiscard, null))
                        return;
                    _events.Publish(new CardEffectRequestedEvent(id, actor, card.Definition, null));
                }
                _reactions.FinishLockedCard();
            });
            _commands.Drain();
        }
    }
}
