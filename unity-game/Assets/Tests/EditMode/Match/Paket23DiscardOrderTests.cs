using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket23DiscardOrderTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 22);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer StartMatch(ulong seed)
        {
            var clock = new Clock();
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        [Test]
        public void DiscardPiles_ProjectInExactLifoOrder_LastInFirstOut()
        {
            using var server = StartMatch(235);
            var deck = GetDeck(server);

            CardInstance[] doors = deck.Cards.Where(c => c.DeckType == CardDeckType.Door && c.Zone == CardZone.InHand).Take(3).ToArray();
            CardInstance[] treasures = deck.Cards.Where(c => c.DeckType == CardDeckType.Treasure && c.Zone == CardZone.InHand).Take(3).ToArray();
            Assert.That(doors.Length, Is.EqualTo(3));
            Assert.That(treasures.Length, Is.EqualTo(3));

            // Discard A first, B second, C last
            foreach (CardInstance d in doors)
                Assert.That(deck.TryMove(d.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard), Is.True);
            foreach (CardInstance t in treasures)
                Assert.That(deck.TryMove(t.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard), Is.True);

            ClientMatchState state = server.CreateClientState(Host);

            CardInstanceId[] projectedDoorIds = state.View.Cards
                .Where(c => c.Zone == CardZone.InDiscard && c.DeckType == CardDeckType.Door)
                .Select(c => c.Id)
                .ToArray();
            Assert.That(projectedDoorIds, Is.EqualTo(new[] { doors[2].Id, doors[1].Id, doors[0].Id }));
            Assert.That(state.Piles.First(p => p.Kind == CardDeckType.Door).TopDiscard.Value.Id, Is.EqualTo(doors[2].Id));

            CardInstanceId[] projectedTreasureIds = state.View.Cards
                .Where(c => c.Zone == CardZone.InDiscard && c.DeckType == CardDeckType.Treasure)
                .Select(c => c.Id)
                .ToArray();
            Assert.That(projectedTreasureIds, Is.EqualTo(new[] { treasures[2].Id, treasures[1].Id, treasures[0].Id }));
            Assert.That(state.Piles.First(p => p.Kind == CardDeckType.Treasure).TopDiscard.Value.Id, Is.EqualTo(treasures[2].Id));
        }
    }
}
