using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    public enum WinConditionOutcome { Ongoing, SoloVictory, SharedVictory }

    /// <summary>A participant's current levels and identity relevant to a victory calculation.</summary>
    public readonly struct VictorySeat
    {
        public VictorySeat(PlayerId player, int level, bool isCleric = false)
        {
            Player = player;
            Level = level;
            IsCleric = isCleric;
        }

        public PlayerId Player { get; }
        public int Level { get; }
        public bool IsCleric { get; }
    }

    /// <summary>The winning set and the common event that produced it.</summary>
    public readonly struct VictoryResult
    {
        private readonly IReadOnlyList<PlayerId> _winners;

        internal VictoryResult(WinConditionOutcome outcome, LevelChangeSource trigger, List<PlayerId> winners)
        {
            Outcome = outcome;
            Trigger = trigger;
            _winners = winners.AsReadOnly();
        }

        public WinConditionOutcome Outcome { get; }
        public LevelChangeSource Trigger { get; }
        public IReadOnlyList<PlayerId> Winners => _winners ?? Array.Empty<PlayerId>();
    }

    public interface IWinConditionEvaluator
    {
        VictoryResult Evaluate(IReadOnlyList<VictorySeat> players, LevelChangeSource trigger);
    }

    /// <summary>Resolves the winners only after all changes from the same event are applied.</summary>
    public sealed class WinConditionEvaluator : IWinConditionEvaluator
    {
        public VictoryResult Evaluate(IReadOnlyList<VictorySeat> players, LevelChangeSource trigger)
        {
            if (players == null)
                throw new ArgumentNullException(nameof(players));

            var winners = new List<PlayerId>(2);
            foreach (VictorySeat player in players)
            {
                if (player.Level == LevelResolver.WinningLevel && !winners.Contains(player.Player))
                    winners.Add(player.Player);
            }

            if (winners.Count == 1)
                return new VictoryResult(WinConditionOutcome.SoloVictory, trigger, winners);
            if (winners.Count > 1 && trigger is LevelChangeSource.DivineIntervention or LevelChangeSource.MonsterKill)
                return new VictoryResult(WinConditionOutcome.SharedVictory, trigger, winners);

            return default;
        }

        /// <summary>Applies a single Divine Intervention to every eligible Cleric simultaneously.</summary>
        public VictoryResult ApplyDivineIntervention(IList<VictorySeat> players)
        {
            if (players == null)
                throw new ArgumentNullException(nameof(players));

            var updated = new VictorySeat[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                VictorySeat seat = players[i];
                if (seat.IsCleric)
                {
                    int level = LevelResolver.Resolve(seat.Level, 1, LevelChangeSource.DivineIntervention);
                    seat = new VictorySeat(seat.Player, level, true);
                    players[i] = seat;
                }
                updated[i] = seat;
            }
            return Evaluate(updated, LevelChangeSource.DivineIntervention);
        }

        /// <summary>Applies the Dismemberment Kneepads case where a forced Elf may make level ten.</summary>
        public VictoryResult ApplyForcedElfWin(ref VictorySeat owner, ref VictorySeat helper, int monsterCount)
        {
            owner = new VictorySeat(owner.Player, LevelResolver.Resolve(owner.Level, monsterCount), owner.IsCleric);
            helper = new VictorySeat(helper.Player, LevelResolver.Resolve(helper.Level, monsterCount,
                LevelChangeSource.ForcedElfVictory), helper.IsCleric);
            return Evaluate(new[] { owner, helper }, LevelChangeSource.ForcedElfVictory);
        }
    }
}
