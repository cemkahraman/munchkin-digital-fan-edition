using System;
using System.Linq;
using Munchkin.Infrastructure.Networking;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class LobbySessionStateTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);
        private static readonly PlayerId Bot = new PlayerId(4);

        [Test]
        public void LobbyPollingBeforeMatchHasNoMandatoryChoiceOrCards()
        {
            using var server = CreateServer();
            Assert.That(server.GetMandatoryChoiceActor(), Is.Null);
            server.UpdateConnections(server.GetMandatoryChoiceActor());
            server.AdvancePostCombatWindow();
            server.DrainCommands();
            var state = server.CreateClientState(Host);
            Assert.That(state.TurnNumber, Is.Zero);
            Assert.That(state.View.Cards, Is.Empty);
            Assert.That(state.Seats.Count, Is.EqualTo(1));
        }

        [Test]
        public void ChangedRules_ResetHumanReadinessAndApplyAtStart()
        {
            var server = CreateServer();
            var lobby = server.Lobby;
            Assert.That(lobby.AllowHelperBailoutEscape, Is.False);
            Assert.That(lobby.TryJoin(Guest), Is.True);
            Assert.That(lobby.TryJoin(Other), Is.True);
            Assert.That(lobby.TryAddBot(Host, Bot, "Bot", LobbyGender.Male), Is.True);
            Ready(lobby, Host, Guest, Other);
            string[] packs = { "base_game", "unnatural_axe" };
            Assert.That(lobby.TrySetRules(Guest, packs, true), Is.False);
            Assert.That(lobby.TrySetRules(Host, packs, true), Is.True);
            Assert.That(lobby.Seats[0].IsReady || lobby.Seats[1].IsReady || lobby.Seats[2].IsReady, Is.False);
            Assert.That(lobby.Seats[3].IsReady, Is.True);
            Assert.That(server.TryStartPrepared(Host, 29), Is.False);
            Ready(lobby, Host, Guest, Other);
            Assert.That(lobby.TrySetRules(Host, new[] { "unnatural_axe", "base_game" }, true), Is.True);
            Assert.That(server.TryStartPrepared(Host, 29), Is.True);
            Assert.That(lobby.State, Is.EqualTo(LobbySessionState.InMatch));
            Assert.That(lobby.EnabledExpansions, Is.EqualTo(packs));
            Assert.That(lobby.AllowHelperBailoutEscape, Is.True);
            Assert.That(lobby.CanManage(Host), Is.False);
            Assert.That(lobby.TrySetRules(Host, new[] { "base_game" }, false), Is.False);
            Assert.That(server.GetClientUpdate(Host).View.HandCounts[Bot], Is.EqualTo(8));
        }

        [Test]
        public void StartRejectsTooFewSeatsAndMissingProfileOrApproval()
        {
            var server = CreateServer();
            var lobby = server.Lobby;
            lobby.TryJoin(Guest);
            Ready(lobby, Host, Guest);
            Assert.That(server.TryStartPrepared(Host, 44), Is.False);
            lobby.TryJoin(Other);
            Assert.That(lobby.TrySetReady(Other, true), Is.False);
            lobby.TrySetProfile(Other, "Other", LobbyGender.Female);
            Assert.That(server.TryStartPrepared(Host, 44), Is.False);
            lobby.TrySetReady(Other, true);
            Assert.That(server.TryStartPrepared(Guest, 44), Is.False);
            Assert.That(server.TryStartPrepared(Host, 44), Is.True);
        }

        [Test]
        public void NonCombatTurnProjectsOnlyDonorsExcessAndAdvancesOnce()
        {
            // Seed 2 reveals an ordinary door for this three-seat base catalog.
            using var server = CreateServer();
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            Ready(server.Lobby, Host, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, 2), Is.True);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = actor == Host ? Guest : Host;
            Assert.That(server.TryKickOpenTheDoor(other), Is.False);
            Assert.That(server.TryKickOpenTheDoor(actor), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.KickOpenTheDoor));
            Assert.That(server.TryResolveRevealedDoor(actor), Is.True);
            Assert.That(server.CreateClientState(actor).View.HandCounts[actor], Is.EqualTo(9));
            Assert.That(server.TryLootTheRoom(actor), Is.True);
            Assert.That(server.TryEndTurn(actor), Is.True);
            ClientMatchState state = server.CreateClientState(actor);
            int excess = state.CharityExcess;
            Assert.That(excess, Is.GreaterThan(0));
            Assert.That(server.CreateClientState(other).CharityExcess, Is.Zero);
            byte[] bytes = MatchWireCodec.WriteState(state);
            Assert.That(MatchWireCodec.TryReadState(bytes, out var decoded), Is.True);
            Assert.That(decoded.CharityExcess, Is.EqualTo(excess));
            var cards = state.View.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand)
                .Take(excess).Select(c => new MatchCardSelection(c.Id, other));
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Charity, cards: cards)), Is.True);
            Assert.That(server.TryAdvanceTurn(), Is.True);
            Assert.That(server.TryAdvanceTurn(), Is.False);
            Assert.That(server.CurrentTurnNumber, Is.EqualTo(2));
            Assert.That(server.ActiveTurnPlayer, Is.Not.EqualTo(actor));
        }

        [Test]
        public void LocalBotCompletesOrdinaryTurnAndReturnsControlToHuman()
        {
            using var server = CreateServer();
            Ready(server.Lobby, Host);
            Assert.That(server.Lobby.TryAddBot(Host, Guest, "Fox", LobbyGender.Female, 3), Is.True);
            Assert.That(server.Lobby.TryAddBot(Host, Other, "Lynx", LobbyGender.Male, 4), Is.True);
            Assert.That(server.Lobby.TrySetAvatar(Host, ClientSeatState.AvatarCount), Is.False);
            Assert.That(server.TryStartPrepared(Host, 11), Is.True);
            Assert.That(server.ActiveTurnPlayer, Is.Not.EqualTo(Host));
            for (int step = 0; step < 24 && server.TryStepLocalBot(); step++) { }
            Assert.That(server.CurrentTurnPhase, Is.Not.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(server.TryAdvanceTurn(), Is.True);
            Assert.That(server.ActiveTurnPlayer, Is.EqualTo(Host));
            var state = server.CreateClientState(Host);
            Assert.That(server.TryStepLocalBot(), Is.False);
            Assert.That(state.View.Cards.Any(c => c.Zone == CardZone.InHand && c.OwnerId != Host), Is.False);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state), out var decoded), Is.True);
            Assert.That(decoded.Seats.Single(s => s.Id == Guest).Avatar, Is.EqualTo(3));
        }

        internal static void Ready(LobbySessionStateMachine lobby, params PlayerId[] ids)
        {
            foreach (PlayerId id in ids)
            {
                Assert.That(lobby.TrySetProfile(id, "Player " + id.Value, LobbyGender.Female), Is.True);
                Assert.That(lobby.TrySetReady(id, true), Is.True);
            }
        }

        internal static MatchServer CreateServer(IServerClock calendar = null) =>
            new MatchServer(Host,
                new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath)),
                calendar ?? new ServerClock(), new MonotonicClock(), new DomainEventBus());
    }
}
