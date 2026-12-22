using System;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class ReconnectAndBotTakeoverTests
    {
        [Test]
        public void HeartbeatTimeoutWaitAndStrictMajorityDriveTheSeat()
        {
            using var fixture = new SprintThreeFixture(4);
            var server = fixture.Server;
            PlayerId missing = fixture.Seats[3];
            int disconnects = 0;
            server.DisconnectRequested += seat => disconnects++;
            fixture.Clock.CurrentTicks = 9999;
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            Assert.That(server.IsReconnectPaused, Is.False);
            fixture.Clock.CurrentTicks = 10000;
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            Assert.That(disconnects, Is.EqualTo(1));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.TurnPaused));
            fixture.Clock.CurrentTicks = 69999;
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            Assert.That(server.HasReconnectVote(missing), Is.False);
            fixture.Clock.CurrentTicks = 70000;
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            Assert.That(server.HasReconnectVote(missing), Is.True);
            Assert.That(server.VoteForBot(missing, fixture.Seats[0], true), Is.True);
            Assert.That(server.VoteForBot(missing, fixture.Seats[0], true), Is.False);
            Assert.That(server.VoteForBot(missing, new PlayerId(999), true), Is.False);
            server.UpdateConnections();
            Assert.That(server.IsReconnectPaused, Is.True);
            server.VoteForBot(missing, fixture.Seats[1], true);
            server.UpdateConnections();
            Assert.That(server.GetSeatControl(missing), Is.EqualTo(SeatControl.TempBotControlled));
            Assert.That(server.IsReconnectPaused, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TieOrFifteenSecondTimeoutStartsAnotherSixtySecondWait(bool timeout)
        {
            using var fixture = new SprintThreeFixture();
            var missing = fixture.Seats[2];
            fixture.Clock.CurrentTicks = 70000;
            fixture.KeepConnectedExcept(missing);
            fixture.Server.UpdateConnections();
            fixture.Server.VoteForBot(missing, fixture.Seats[0], true);
            if (!timeout)
                fixture.Server.VoteForBot(missing, fixture.Seats[1], false);
            fixture.Clock.CurrentTicks += timeout ? 15000 : 0;
            fixture.KeepConnectedExcept(missing);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.HasReconnectVote(missing), Is.False);
            fixture.Clock.CurrentTicks += 59999;
            fixture.KeepConnectedExcept(missing);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.HasReconnectVote(missing), Is.False);
            fixture.Clock.CurrentTicks++;
            fixture.KeepConnectedExcept(missing);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.HasReconnectVote(missing), Is.True);
        }

        [Test]
        public void NoConnectedVotersNeverOpenABallot()
        {
            using var fixture = new SprintThreeFixture();
            fixture.Clock.CurrentTicks = 70000;
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Seats.Any(fixture.Server.HasReconnectVote), Is.False);
            Assert.That(fixture.Server.IsReconnectPaused, Is.True);
        }

        [Test]
        public void ConcurrentDisconnectsKeepTheirOwnWaitDeadlines()
        {
            using var fixture = new SprintThreeFixture(4);
            var a = fixture.Seats[2];
            var b = fixture.Seats[3];
            fixture.Clock.CurrentTicks = 5000;
            fixture.Server.RecordHeartbeat(b);
            fixture.Clock.CurrentTicks = 10000;
            fixture.KeepConnectedExcept(a, b);
            fixture.Server.UpdateConnections();
            fixture.Clock.CurrentTicks = 15000;
            fixture.KeepConnectedExcept(a, b);
            fixture.Server.UpdateConnections();
            fixture.Clock.CurrentTicks = 70000;
            fixture.KeepConnectedExcept(a, b);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.HasReconnectVote(a), Is.True);
            Assert.That(fixture.Server.HasReconnectVote(b), Is.False);
            fixture.Clock.CurrentTicks = 75000;
            fixture.KeepConnectedExcept(a, b);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.HasReconnectVote(b), Is.True);
        }

        [Test]
        public void ReturningHumanWaitsForExactlyOneCommittedBotActionAndReceivesPrivateResync()
        {
            using var fixture = new SprintThreeFixture(4);
            PlayerId missing = fixture.Seats[3];
            var server = fixture.Server;
            byte[] token = server.GetSeatSessionToken(missing);
            GiveToBot(fixture, missing);
            Assert.That(server.BeginBotThinking(missing), Is.True);
            Assert.That(server.CommitBotAction(missing), Is.True);
            int resyncs = 0;
            server.FullResyncReady += (seat, resync) =>
            {
                Assert.That(seat, Is.EqualTo(missing));
                Assert.That(resync.Cards.View.Viewer, Is.EqualTo(missing));
                Assert.That(resync.Cards.View.Cards.Where(card => card.Zone == CardZone.InHand)
                    .All(card => card.OwnerId == missing), Is.True);
                resyncs++;
            };
            byte[] wrong = (byte[])token.Clone();
            wrong[0] ^= 1;
            Assert.That(server.TryReconnect(missing, wrong), Is.False);
            Assert.That(server.TryReconnect(missing, token), Is.True);
            Assert.That(resyncs, Is.Zero);
            Assert.That(server.GetSeatControl(missing), Is.EqualTo(SeatControl.TempBotControlled));
            Assert.That(server.BeginBotThinking(missing), Is.False);
            Assert.That(server.CompleteBotAction(missing), Is.True);
            Assert.That(server.GetSeatControl(missing), Is.EqualTo(SeatControl.ConnectedHuman));
            Assert.That(resyncs, Is.EqualTo(1));
            Assert.That(server.CompleteBotAction(missing), Is.False);
            Assert.That(server.TryReconnect(missing, token), Is.True);
            Assert.That(resyncs, Is.EqualTo(1));
        }

        [Test]
        public void ReconnectPauseCancelsEveryBotThinkingTimer()
        {
            using var fixture = new SprintThreeFixture(4);
            PlayerId bot = fixture.Seats[3];
            GiveToBot(fixture, bot);
            Assert.That(fixture.Server.BeginBotThinking(bot), Is.True);
            fixture.Clock.CurrentTicks += 10000;
            fixture.KeepConnectedExcept(bot, fixture.Seats[2]);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.CommitBotAction(bot), Is.False);
            Assert.That(fixture.Server.IsReconnectPaused, Is.True);
        }

        [Test]
        public void MandatoryActionAfkUsesTheSameMajorityVoteAtOneHundredTwentySeconds()
        {
            using var fixture = new SprintThreeFixture();
            var actor = fixture.Seats[2];
            fixture.Clock.CurrentTicks = 119999;
            fixture.KeepConnectedExcept();
            fixture.Server.UpdateConnections(actor);
            Assert.That(fixture.Server.HasReconnectVote(actor), Is.False);
            fixture.Clock.CurrentTicks++;
            fixture.KeepConnectedExcept();
            fixture.Server.UpdateConnections(actor);
            Assert.That(fixture.Server.HasReconnectVote(actor), Is.True);
        }

        [Test]
        public void AcceptedGameplayActionRestartsTheAfkClock()
        {
            using var fixture = new SprintThreeFixture();
            PlayerId actor = fixture.Server.ActiveTurnPlayer.Value;
            fixture.Clock.CurrentTicks = 119999;
            fixture.KeepConnectedExcept();
            Assert.That(fixture.Server.TryKickOpenTheDoor(actor), Is.True);
            fixture.Clock.CurrentTicks = 120000;
            fixture.Server.UpdateConnections(actor);
            Assert.That(fixture.Server.HasReconnectVote(actor), Is.False);
            fixture.Clock.CurrentTicks = 239999;
            fixture.KeepConnectedExcept();
            fixture.Server.UpdateConnections(actor);
            Assert.That(fixture.Server.HasReconnectVote(actor), Is.True);
        }

        [Test]
        public void AfkClockExcludesTheReconnectWaitForOtherConnectedHumans()
        {
            using var fixture = new SprintThreeFixture();
            PlayerId actor = fixture.Server.ActiveTurnPlayer.Value;
            PlayerId missing = fixture.Seats.First(seat => seat != actor);
            fixture.Clock.CurrentTicks = 10000;
            fixture.KeepConnectedExcept(missing);
            fixture.Server.UpdateConnections(actor);
            fixture.Clock.CurrentTicks = 100000;
            fixture.Server.TryReconnect(missing, fixture.Server.GetSeatSessionToken(missing));
            fixture.KeepConnectedExcept();
            fixture.Server.UpdateConnections(actor);
            Assert.That(fixture.Server.HasReconnectVote(actor), Is.False);
            fixture.Clock.CurrentTicks = 210000;
            fixture.KeepConnectedExcept();
            fixture.Server.UpdateConnections(actor);
            Assert.That(fixture.Server.HasReconnectVote(actor), Is.True);
        }

        internal static void GiveToBot(SprintThreeFixture fixture, PlayerId missing)
        {
            fixture.Clock.CurrentTicks = 70000;
            fixture.KeepConnectedExcept(missing);
            fixture.Server.UpdateConnections();
            foreach (PlayerId seat in fixture.Seats.Where(seat => seat != missing).Take(2))
                fixture.Server.VoteForBot(missing, seat, true);
            fixture.Server.UpdateConnections();
            Assert.That(fixture.Server.GetSeatControl(missing), Is.EqualTo(SeatControl.TempBotControlled));
        }
    }
}
