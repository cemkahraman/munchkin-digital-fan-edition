using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Networking
{
    public sealed class EscapeResultWireTests
    {
        [TestCase(1, 0, true)]
        [TestCase(6, 4, false)]
        public void AuthoritativeEscapeResultOverridesTheRawDieAndSurvivesClockRoundingAndWire(int die, int modifier, bool success)
        {
            var a = new PlayerId(1); var b = new PlayerId(2); var c = new PlayerId(3);
            var combat = new CombatState(1, a, new CardInstanceId(15), CombatStage.EscapeWindow,
                1, 20, false, modifier, die, 2, 5, escapingPlayer: b, helper: b,
                escapeMonster: new CardInstanceId(15), escapeCount: 2, escapeMonsterTitle: "Monster",
                escapeRollSucceeded: success);
            Assert.That(combat.EscapeRollSucceeded, Is.EqualTo(success));
            Assert.That(combat.EscapeRollSucceeded, Is.Not.EqualTo(die + modifier >= 5));
            var view = new ClientViewState(a, Array.Empty<VisibleCard>(),
                new Dictionary<PlayerId, int> { [a] = 0, [b] = 0, [c] = 0 }, Array.Empty<VisibleCard>());
            var seats = new[] {
                new ClientSeatState(a, "A", false, 1, true, 1, 0, false, 0),
                new ClientSeatState(b, "B", false, 1, true, 1, 0, false, 0),
                new ClientSeatState(c, "C", false, 1, true, 1, 0, false, 0) };
            var state = new ClientMatchState(view, seats, TurnPhase.CombatSubflow, a, 1, 0, 10000, combat: combat);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state.WithClocks(0, 9000)), out var copy), Is.True);
            Assert.That(copy.Combat.EscapeRollSucceeded, Is.EqualTo(success));
            Assert.That(copy.Combat.EscapingPlayer, Is.EqualTo(b));
        }
    }
}
