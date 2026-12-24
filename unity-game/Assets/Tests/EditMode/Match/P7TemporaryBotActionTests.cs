using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class P7TemporaryBotActionTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void DisconnectCancelsOnlyUncommittedContentionAndPreservesWindowDeadline(bool lockBeforePause)
        {
            using var fixture = new SprintThreeFixture();
            var actor = fixture.Seats.First(s => s != fixture.Server.ActiveTurnPlayer.Value);
            var card = fixture.Hand(actor).First(c => c.CardId == "response");
            var deck = (CardDeckEngine)typeof(MatchServer)
                .GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fixture.Server);
            var arbiter = new ReactionFifoArbiter(deck, fixture.Clock, new SeededRng(123));
            var context = new CardPlayContext(actor, fixture.Server.ActiveTurnPlayer.Value,
                CardPlayWindow.PostCombatWindow8s);
            Assert.That(arbiter.Submit(card.Id, in context, 0), Is.EqualTo(PostCombatSubmission.Contending));
            if (lockBeforePause)
            {
                fixture.Clock.CurrentTicks = 150;
                Assert.That(arbiter.Advance(), Is.EqualTo(PostCombatWindowState.PostCombatLockedSingle));
            }
            fixture.Clock.CurrentTicks = 1000;
            arbiter.Pause(cancelPendingContention: true);
            fixture.Clock.CurrentTicks = 6000;
            arbiter.Resume(restartWindow: false);
            if (lockBeforePause)
            {
                Assert.That(arbiter.AcceptedCardId, Is.EqualTo(card.Id));
                Assert.That(arbiter.Advance(), Is.EqualTo(PostCombatWindowState.PostCombatLockedSingle));
            }
            else
            {
                Assert.That(arbiter.RemainingMilliseconds, Is.EqualTo(19000));
                Assert.That(arbiter.Advance(), Is.EqualTo(PostCombatWindowState.Open));
                Assert.That(arbiter.AcceptedCardId, Is.Null);
                fixture.Clock.CurrentTicks = 25150;
                Assert.That(arbiter.Advance(), Is.EqualTo(PostCombatWindowState.VictoryResolution));
                Assert.That(fixture.Hand(actor).Any(c => c.Id == card.Id), Is.True);
            }
        }

        [Test]
        public void VotedTemporaryBotActuallyOpensDoorAndHumanReturnStopsFurtherBotActions()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            var actor = server.ActiveTurnPlayer.Value;
            var token = server.GetSeatSessionToken(actor);
            var before = fixture.Hand(actor).Select(c => c.Id).ToArray();
            ReconnectAndBotTakeoverTests.GiveToBot(fixture, actor);
            Assert.That(server.TryStepLocalBot(), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.Not.EqualTo(TurnPhase.StartOfTurnPrep));
            Assert.That(server.BeginBotThinking(actor), Is.True, "The driver must release its committed action boundary.");
            Assert.That(server.TryReconnect(actor, token), Is.True);
            Assert.That(server.GetSeatControl(actor), Is.EqualTo(SeatControl.ConnectedHuman));
            Assert.That(server.CommitBotAction(actor), Is.False, "Return cancels an uncommitted thought.");
            Assert.That(server.TryStepLocalBot(), Is.False);
            Assert.That(before.All(id => fixture.Hand(actor).Any(c => c.Id == id)), Is.True,
                "Takeover and return preserve the player's original hand.");
        }

        [Test]
        public void TemporaryBotTakesExactlyOneDeathLootPickAndThenStopsWhenHumanIsNext()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            var owner = server.ActiveTurnPlayer.Value;
            Assert.That(server.TryKickOpenTheDoor(owner), Is.True);
            Assert.That(server.TryResolveCombatDeaths(new[] { new DeathLootCasualty(owner) }), Is.True);
            var looting = (DeathLootingResolver)typeof(MatchServer)
                .GetField("_deathLooting", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            var picker = looting.CurrentPicker.Value;
            ReconnectAndBotTakeoverTests.GiveToBot(fixture, picker);
            int count = fixture.Hand(picker).Count();
            Assert.That(server.TryStepLocalBot(), Is.True);
            Assert.That(fixture.Hand(picker).Count(), Is.EqualTo(count + 1));
            Assert.That(looting.CurrentPicker, Is.Not.EqualTo(picker));
            Assert.That(server.TryStepLocalBot(), Is.False);
        }

        [Test]
        public void BotDriverIsSafeBeforeMatchStarts()
        {
            using var server = LobbySessionStateTests.CreateServer();
            Assert.That(server.TryStepLocalBot(), Is.False);
        }
    }
}
