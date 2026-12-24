using System;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket4DeliBaltaTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);
        private static readonly PlayerId[] Seats = { Host, Guest, Other };

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 21);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer CreateLobby()
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var clock = new Clock();
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Host, Guest, Other);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        [Test]
        public void BaseOnly_Deals168TotalCards_And_WithDeliBalta_Deals276TotalCards()
        {
            using (var baseServer = CreateLobby())
            {
                Assert.That(baseServer.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.SetRules, value: 0)), Is.True);
                LobbySessionStateTests.Ready(baseServer.Lobby, Host, Guest, Other);
                Assert.That(baseServer.TryStartPrepared(Host, 101), Is.True);
                var deck = GetDeck(baseServer);
                Assert.That(deck.Cards.Count, Is.EqualTo(168));
                Assert.That(deck.Cards.Count(c => c.Definition.ExpansionId == LobbySessionStateMachine.DeliBaltaExpansion), Is.EqualTo(0));
            }

            using (var fullServer = CreateLobby())
            {
                Assert.That(fullServer.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.SetRules, value: 1)), Is.True);
                LobbySessionStateTests.Ready(fullServer.Lobby, Host, Guest, Other);
                Assert.That(fullServer.TryStartPrepared(Host, 101), Is.True);
                var deck = GetDeck(fullServer);
                Assert.That(deck.Cards.Count, Is.EqualTo(276));
                Assert.That(deck.Cards.Count(c => c.Definition.ExpansionId == LobbySessionStateMachine.DeliBaltaExpansion), Is.EqualTo(108));
            }
        }

        [Test]
        public void SetRules_ToggleDeliBalta_ResetsHumanReady_AndRejectsNonHost()
        {
            using var server = CreateLobby();
            Assert.That(server.Lobby.Seats.All(s => s.IsReady), Is.True);

            Assert.That(server.TryApplyCommand(Guest, new MatchCommand(MatchCommandKind.SetRules, value: 1)), Is.False);
            Assert.That(server.Lobby.EnabledExpansions, Does.Not.Contain(LobbySessionStateMachine.DeliBaltaExpansion));

            Assert.That(server.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.SetRules, value: 1)), Is.True);
            Assert.That(server.Lobby.EnabledExpansions, Does.Contain(LobbySessionStateMachine.BaseExpansion));
            Assert.That(server.Lobby.EnabledExpansions, Does.Contain(LobbySessionStateMachine.DeliBaltaExpansion));
            Assert.That(server.Lobby.Seats.Where(s => !s.IsBot).All(s => !s.IsReady), Is.True);
        }

        [Test]
        public void FullDisplayCatalog_ContainsAll249UniqueDefinitionsAnd276Copies()
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            LoadedCardCatalog catalog = loader.LoadAndValidate(
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, true);
            Assert.That(catalog.CardsById.Count, Is.EqualTo(249));
            Assert.That(catalog.TotalPhysicalCopies, Is.EqualTo(276));
            Assert.That(catalog.CardsById.Values.Count(c => c.ExpansionId == LobbySessionStateMachine.DeliBaltaExpansion), Is.EqualTo(102));
        }

        [Test]
        public void WireCodec_RoundTrips_SetRules_DeliBalta()
        {
            var cmd = new MatchCommand(MatchCommandKind.SetRules, value: 1);
            byte[] bytes = MatchWireCodec.WriteCommand(cmd, 9, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(bytes, Seats, out MatchCommand decoded, out uint seq), Is.True);
            Assert.That(seq, Is.EqualTo(9));
            Assert.That(decoded.Kind, Is.EqualTo(MatchCommandKind.SetRules));
            Assert.That(decoded.Value, Is.EqualTo(1));
        }
    }
}
