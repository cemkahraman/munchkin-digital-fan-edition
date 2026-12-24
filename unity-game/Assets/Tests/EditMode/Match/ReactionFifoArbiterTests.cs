using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class ReactionFifoArbiterTests
    {
        [TestCase(2050, 0, 2050)]
        [TestCase(2090, 120, 2030)]
        [TestCase(2250, 800, 2100)]
        [TestCase(20, 120, 0)]
        [TestCase(8000, 0, 8000)]
        public void CompensationUsesMeasuredHalfRttAndBounds(long arrival, double rtt, double expected) =>
            Assert.That(PostCombatWindowArbiter.CompensatedReactionMilliseconds(arrival, rtt), Is.EqualTo(expected));

        [TestCase(2050, 2090)]
        [TestCase(7950, 8000)]
        public void ServerGatewayUsesArrivalClockAndKeepsTheLosingCard(int first, int second)
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            server.TryKickOpenTheDoor(server.ActiveTurnPlayer.Value);
            Assert.That(server.TryBeginCombatVictory(1), Is.True);
            PlayerId[] opponents = fixture.Seats.Where(seat => seat != server.ActiveTurnPlayer).ToArray();
            CardInstanceId a = fixture.Hand(opponents[0]).First(card => card.CardId == "response").Id;
            CardInstanceId b = fixture.Hand(opponents[1]).First(card => card.CardId == "response").Id;
            fixture.Clock.CurrentTicks = first;
            Assert.That(server.QueuePostCombatReaction(opponents[0], a, 0), Is.True);
            fixture.Clock.CurrentTicks = second;
            Assert.That(server.QueuePostCombatReaction(opponents[1], b, 120), Is.True);
            server.AdvancePostCombatWindow();
            fixture.Clock.CurrentTicks = first + 150;
            server.AdvancePostCombatWindow();
            Assert.That(server.AcceptedReactionCard, Is.EqualTo(b));
            Assert.That(fixture.Hand(opponents[0]).Any(card => card.Id == a), Is.True);
        }

        [Test]
        public void HostCannotClaimRemoteRttAndWinnerCannotPlayIntoItsOwnWindow()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            PlayerId active = server.ActiveTurnPlayer.Value;
            server.TryKickOpenTheDoor(active);
            server.TryBeginCombatVictory(1);
            fixture.Clock.CurrentTicks = 20000;
            server.QueuePostCombatReaction(active, fixture.Hand(active).First().Id, 0);
            PlayerId host = fixture.Seats[0];
            if (host != active)
                server.QueuePostCombatReaction(host, fixture.Hand(host).First(card => card.CardId == "response").Id, 800);
            server.DrainCommands();
            Assert.That(server.GetReactionSubmission(active), Is.EqualTo(PostCombatSubmission.IllegalCard));
            if (host != active)
                Assert.That(server.GetReactionSubmission(host), Is.EqualTo(PostCombatSubmission.TooLate));
            Assert.That(server.QueuePostCombatReaction(new PlayerId(999), new CardInstanceId(1), 0), Is.False);
            Assert.That(server.QueuePostCombatReaction(host, new CardInstanceId(1), double.NaN), Is.False);
        }

        [Test]
        public void NestedDrainPreservesCommandOrderAndRecoversAfterAnException()
        {
            var queue = new CommandQueue();
            var order = new List<int>();
            queue.Enqueue(() =>
            {
                order.Add(1);
                queue.Enqueue(() => order.Add(3));
                queue.Drain();
                order.Add(2);
            });
            queue.Drain();
            Assert.That(order, Is.EqualTo(new[] { 1, 2, 3 }));
            queue.Enqueue(() => throw new InvalidOperationException());
            queue.Enqueue(() => order.Add(4));
            Assert.Throws<InvalidOperationException>(queue.Drain);
            queue.Drain();
            Assert.That(order.Last(), Is.EqualTo(4));
        }

        [Test]
        public void AcceptedCardMoveCannotReenterTheArbiterAndSpendASecondSlot()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            server.TryKickOpenTheDoor(server.ActiveTurnPlayer.Value);
            server.TryBeginCombatVictory(1);
            var opponent = fixture.Seats.First(seat => seat != server.ActiveTurnPlayer);
            var cards = fixture.Hand(opponent).Where(card => card.CardId == "response").ToArray();
            fixture.Clock.CurrentTicks = 100;
            server.QueuePostCombatReaction(opponent, cards[0].Id, 0);
            using var subscription = fixture.Events.Subscribe<CardOwnershipOrZoneChangedEvent>(
                (in CardOwnershipOrZoneChangedEvent change) =>
                {
                    if (change.NewZone != CardZone.Resolving)
                        return;
                    server.QueuePostCombatReaction(opponent, cards[1].Id, 0);
                    server.DrainCommands();
                });
            fixture.Clock.CurrentTicks = 250;
            server.AdvancePostCombatWindow();
            Assert.That(server.AcceptedReactionCard, Is.EqualTo(cards[0].Id));
            Assert.That(fixture.Hand(opponent).Any(card => card.Id == cards[1].Id), Is.True);
        }
    }

    internal sealed class SprintThreeFixture : ICardCatalogLoader, IDisposable
    {
        internal sealed class TestClock : IMonotonicClock
        {
            public long CurrentTicks { get; set; }
            public double ElapsedMillisecondsSince(long startTicks) => CurrentTicks - startTicks;
        }

        public readonly TestClock Clock = new TestClock();
        public readonly DomainEventBus Events = new DomainEventBus();
        public readonly PlayerId[] Seats;
        public readonly MatchServer Server;

        public SprintThreeFixture(int count = 3, bool includeBot = false)
        {
            Seats = Enumerable.Range(1, count).Select(id => new PlayerId(id)).ToArray();
            Server = new MatchServer(Seats[0], this, new ServerClock(), Clock, Events);
            foreach (var seat in Seats.Skip(1))
            {
                if (includeBot && seat == Seats.Last())
                    Server.Lobby.TryAddBot(Seats[0], seat, "Bot", LobbyGender.Female);
                else
                    Server.Lobby.TryJoin(seat);
            }
            foreach (var seat in Seats)
            {
                if (includeBot && seat == Seats.Last())
                    continue;
                Server.Lobby.TrySetProfile(seat, "Seat " + seat.Value, LobbyGender.Female);
                Server.Lobby.TrySetReady(seat, true);
            }
            Assert.That(Server.TryStartPrepared(Seats[0], 918273645), Is.True);
        }

        public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> expansions, bool verifyManifestHashes)
        {
            var definitions = new Dictionary<string, CardDefinition>(StringComparer.Ordinal)
            {
                ["monster"] = new CardDefinition("monster", "base_game", CardDeckType.Door, CardCategory.Monster, 48),
                ["response"] = new CardDefinition("response", "base_game", CardDeckType.Treasure, CardCategory.Curse, 48,
                    timingWindow: CardTimingWindow.PostCombatWindow)
            };
            return new LoadedCardCatalog(expansions, definitions, new byte[32], 96);
        }

        public IEnumerable<VisibleCard> Hand(PlayerId seat) => Server.GetClientUpdate(seat).View.Cards
            .Where(card => card.OwnerId == seat && card.Zone == CardZone.InHand);

        public void FinishTurn()
        {
            PlayerId active = Server.ActiveTurnPlayer.Value;
            Assert.That(Server.TryKickOpenTheDoor(active), Is.True);
            Server.ResolveCombatVictory(1);
            Assert.That(Server.TryEndTurn(active), Is.True);
            if (Server.CurrentTurnPhase == TurnPhase.Charity)
            {
                PlayerId recipient = Seats.Where(seat => seat != active)
                    .OrderBy(seat => Server.GetPlayerLevel(seat)).First();
                var distribution = Hand(active).Take(Hand(active).Count() - 5)
                    .Select(card => new Munchkin.Core.Turn.CharityDistribution(card.Id, recipient)).ToArray();
                Assert.That(Server.TryDistributeCharity(active, distribution), Is.True);
            }
            Assert.That(Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.TurnEndAutosave));
        }

        public void KeepConnectedExcept(params PlayerId[] missing)
        {
            foreach (PlayerId seat in Seats.Except(missing))
                Server.RecordHeartbeat(seat);
        }

        public void Dispose() => Server.Dispose();
    }
}
