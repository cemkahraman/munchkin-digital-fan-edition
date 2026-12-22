using System.Collections.Generic;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class WinConditionEvaluatorTests
    {
        private static readonly PlayerId First = new PlayerId(1);
        private static readonly PlayerId Second = new PlayerId(2);

        [TestCase(1, -3, LevelChangeSource.Ordinary, 1)]
        [TestCase(9, 1, LevelChangeSource.Ordinary, 9)]
        [TestCase(8, 2, LevelChangeSource.MonsterKill, 10)]
        [TestCase(9, 2, LevelChangeSource.MonsterKill, 10)]
        [TestCase(9, -8, LevelChangeSource.Ordinary, 1)]
        public void LevelsAreClampedByTheirSource(int before, int delta, LevelChangeSource source, int expected)
        {
            Assert.That(LevelResolver.Resolve(before, delta, source), Is.EqualTo(expected));
        }

        [TestCase(4, 400, false, 4)]
        [TestCase(4, 600, false, 4)]
        [TestCase(4, 1200, true, 5)]
        [TestCase(9, 1000, false, 9)]
        [TestCase(8, 2000, false, 8)]
        public void GoldSalesDoNotAccumulateAcrossTransactions(int before, int gold, bool expected, int level)
        {
            Assert.That(LevelResolver.TryResolveSale(before, gold, out int result), Is.EqualTo(expected));
            Assert.That(result, Is.EqualTo(level));
        }

        [TestCase(0, WinConditionOutcome.Ongoing)]
        [TestCase(1, WinConditionOutcome.SoloVictory)]
        [TestCase(2, WinConditionOutcome.SharedVictory)]
        public void DivineInterventionEvaluatesAllClericsTogether(int clerics, WinConditionOutcome outcome)
        {
            var seats = new List<VictorySeat>
            {
                new VictorySeat(First, 9, clerics >= 1),
                new VictorySeat(Second, 9, clerics >= 2)
            };
            var evaluator = new WinConditionEvaluator();
            Assert.That(evaluator.Evaluate(seats, LevelChangeSource.Ordinary).Outcome, Is.EqualTo(WinConditionOutcome.Ongoing));
            VictoryResult result = evaluator.ApplyDivineIntervention(seats);
            Assert.That(result.Outcome, Is.EqualTo(outcome));
            Assert.That(result.Winners.Count, Is.EqualTo(clerics));
            Assert.That(seats[0].Level, Is.EqualTo(clerics >= 1 ? 10 : 9));
            Assert.That(seats[1].Level, Is.EqualTo(clerics >= 2 ? 10 : 9));
        }

        [Test]
        public void ElfCannotVolunteerForImmediateVictoryButMayShareVictoryAfterAnotherMonsterJoins()
        {
            Assert.That(LevelResolver.AllowsVoluntaryHelp(true, 9, 1), Is.False);
            Assert.That(LevelResolver.AllowsVoluntaryHelp(true, 8, 1), Is.True);
            Assert.That(LevelResolver.AllowsVoluntaryHelp(true, 8, 2), Is.False);
            var evaluator = new WinConditionEvaluator();
            var winners = new[]
            {
                new VictorySeat(First, LevelResolver.Resolve(9, 1, LevelChangeSource.MonsterKill)),
                new VictorySeat(Second, LevelResolver.Resolve(8, 2, LevelChangeSource.MonsterKill))
            };
            Assert.That(evaluator.Evaluate(winners, LevelChangeSource.MonsterKill).Outcome,
                Is.EqualTo(WinConditionOutcome.SharedVictory));
            Assert.That(evaluator.Evaluate(winners, LevelChangeSource.Ordinary).Outcome, Is.EqualTo(WinConditionOutcome.Ongoing));
        }

        [Test]
        public void ForcedElfWinsAloneAndOrcBonusRequiresASoloMarginAboveTen()
        {
            var owner = new VictorySeat(First, 8);
            var helper = new VictorySeat(Second, 9);
            var evaluator = new WinConditionEvaluator();
            VictoryResult forced = evaluator.ApplyForcedElfWin(ref owner, ref helper, 1);
            Assert.That(owner.Level, Is.EqualTo(9));
            Assert.That(forced.Outcome, Is.EqualTo(WinConditionOutcome.SoloVictory));
            Assert.That(forced.Winners, Is.EqualTo(new[] { Second }));
            Assert.That(LevelResolver.OrcOverkillBonus(true, true, 15, 5), Is.Zero);
            Assert.That(LevelResolver.OrcOverkillBonus(true, false, 16, 5), Is.Zero);
            Assert.That(LevelResolver.Resolve(9, LevelResolver.OrcOverkillBonus(true, true, 16, 5),
                LevelChangeSource.MonsterKill), Is.EqualTo(10));
        }
    }
}
