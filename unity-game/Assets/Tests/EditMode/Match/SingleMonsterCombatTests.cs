using System;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Feature.Combat;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class SingleMonsterCombatTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 20);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer Start(ulong seed, Clock clock, bool bots = false)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            LobbySessionStateTests.Ready(server.Lobby, Host);
            if (bots)
            {
                server.Lobby.TryAddBot(Host, Guest, "Bot 2", LobbyGender.Male);
                server.Lobby.TryAddBot(Host, Other, "Bot 3", LobbyGender.Female);
            }
            else
            {
                server.Lobby.TryJoin(Guest);
                server.Lobby.TryJoin(Other);
                LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            }
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static void Refresh(MatchServer server, Clock clock, int advance)
        {
            clock.CurrentTicks += advance;
            server.RecordHeartbeat(Host);
            server.RecordHeartbeat(Guest);
            server.RecordHeartbeat(Other);
            server.AdvanceCombat();
        }

        [TestCase(32UL)]
        public void RealDoorVictoryAwardsOnceAndAdvances(ulong seed)
        {
            var clock = new Clock();
            using var server = Start(seed, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            foreach (VisibleCard card in server.CreateClientState(actor).View.Cards.Where(c => c.Zone == CardZone.InHand).ToArray())
                server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, card.Id));
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            var combat = server.CreateClientState(actor).Combat;
            Assert.That(combat, Is.Not.Null);
            Assert.That(combat.Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(combat.CanWin, Is.True);
            int count = server.CreateClientState(actor).View.HandCounts[actor];
            var command = new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: combat.EncounterId);
            Assert.That(server.TryApplyCommand(actor == Host ? Guest : Host, command), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.RunAway, value: combat.EncounterId)), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory,
                value: combat.EncounterId + 1)), Is.False);
            Assert.That(server.TryApplyCommand(actor, command), Is.True);
            Assert.That(server.TryApplyCommand(actor, command), Is.False);
            Refresh(server, clock, 19999);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(1));
            Refresh(server, clock, 151);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(2));
            Assert.That(server.CreateClientState(actor).View.HandCounts[actor], Is.EqualTo(count + combat.Treasures));
            Refresh(server, clock, 9000);
            Assert.That(server.TryApplyCommand(actor, command), Is.False);
            Assert.That(server.CreateClientState(actor).View.HandCounts[actor], Is.EqualTo(count + combat.Treasures));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            FinishTurn(server, actor);
        }

        [TestCase(32UL)]
        [TestCase(455UL)]
        [TestCase(12UL)]
        public void EscapeResolvesAndReconnectKeepsCombatAndPrivateCards(ulong seed)
        {
            var clock = new Clock();
            using var server = Start(seed, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var before = server.CreateClientState(actor).View.Cards.Where(c => c.Zone == CardZone.InHand)
                .Select(c => c.Id).ToArray();
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            CombatState combat = server.CreateClientState(actor).Combat;
            Assert.That(combat.Stage, Is.EqualTo(CombatStage.Decision));
            var run = new MatchCommand(MatchCommandKind.RunAway, value: combat.EncounterId);
            Assert.That(server.TryApplyCommand(actor, run), Is.True);
            byte[] token = server.GetSeatSessionToken(actor);
            Assert.That(server.NotifySeatDisconnected(actor), Is.True);
            Assert.That(server.GetPublicTable().Cards.Any(c => c.Zone == CardZone.InCombat), Is.True);
            Assert.That(server.TryReconnect(actor, token), Is.True);
            var resumed = server.CreateClientState(actor);
            Assert.That(resumed.Combat.EncounterId, Is.EqualTo(combat.EncounterId));
            Assert.That(resumed.View.Cards.Where(c => c.Zone == CardZone.InHand).Select(c => c.Id), Is.EqualTo(before));
            Assert.That(resumed.View.Cards.Any(c => c.Zone == CardZone.InHand && c.OwnerId != actor), Is.False);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(resumed), out var decoded), Is.True);
            Assert.That(decoded.Combat.Die, Is.EqualTo(resumed.Combat.Die));
            Assert.That(decoded.Piles.Count, Is.EqualTo(2));
            Refresh(server, clock, 10000);
            Assert.That(server.CreateClientState(actor).Combat.Stage,
                Is.EqualTo(SingleMonsterRules.Escapes(resumed.Combat.Die, resumed.Combat.EscapeModifier)
                    ? CombatStage.Escaped : CombatStage.BadStuff));
            Assert.That(server.TryApplyCommand(actor, run), Is.False);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(1));
            FinishTurn(server, actor);
        }

        private static void FinishTurn(MatchServer server, PlayerId actor)
        {
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.EndTurn)), Is.True);
            var state = server.CreateClientState(actor);
            if (state.Phase == TurnPhase.Charity)
            {
                int minimum = state.Seats.Min(s => s.Level);
                PlayerId? receiver = state.Seats.Single(s => s.Id == actor).Level == minimum ? (PlayerId?)null :
                    state.Seats.First(s => s.Level == minimum).Id;
                var gifts = state.View.Cards.Where(c => c.Zone == CardZone.InHand && c.OwnerId == actor)
                    .Take(state.CharityExcess).Select(c => new MatchCardSelection(c.Id, receiver)).ToArray();
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Charity, cards: gifts)), Is.True);
            }
            Assert.That(server.TryAdvanceTurn(), Is.True);
            Assert.That(server.CurrentTurnNumber, Is.EqualTo(2));
            Assert.That(server.ActiveTurnPlayer, Is.Not.EqualTo(actor));
        }

        [TestCase(4478UL, false)]
        [TestCase(4478UL, true)]
        public void SlimeDiscardsEquippedFootwearIncludingItsCurse(ulong seed, bool cursed)
        {
            var clock = new Clock();
            using var server = Start(seed, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var boots = server.CreateClientState(actor).View.Cards.Single(c => c.CardId == "base_sandals_of_protection");
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, boots.Id)), Is.True);
            if (cursed) Assert.That(server.TryApplyCursedThingy(boots.Id), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            var combat = server.CreateClientState(actor).Combat;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.RunAway, value: combat.EncounterId)), Is.True);
            Refresh(server, clock, 10000);
            var state = server.CreateClientState(actor);
            Assert.That(state.Combat.Stage, Is.EqualTo(CombatStage.BadStuff));
            Assert.That(state.View.Cards.Single(c => c.Id == boots.Id).Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.HasCursedThingy(boots.Id), Is.False);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(1));
            FinishTurn(server, actor);
        }

        [TestCase(12UL, CombatStage.Won)]
        [TestCase(455UL, CombatStage.Escaped)]
        public void LocalBotFinishesSupportedCombatUsingTheCommandDispatcher(ulong seed, CombatStage expected)
        {
            var clock = new Clock();
            using var server = Start(seed, clock, bots: true);
            Assert.That(server.ActiveTurnPlayer, Is.Not.EqualTo(Host));
            for (int step = 0; step < 40 && server.CurrentTurnNumber == 1; step++)
            {
                Refresh(server, clock, 1000);
                server.TryStepLocalBot();
                server.TryAdvanceTurn();
            }
            Assert.That(server.CurrentTurnNumber, Is.EqualTo(2));
            Assert.That(server.CreateClientState(Host).Combat.Stage, Is.EqualTo(expected));
            Assert.That(server.CreateClientState(Host).View.Cards.Any(c => c.Zone == CardZone.InHand && c.OwnerId != Host), Is.False);
        }

        [Test]
        public void RecentDrawMovementsRevealOnlyTheRecipientsOwnFaces()
        {
            var clock = new Clock();
            using var server = Start(32, clock);
            foreach (PlayerId recipient in new[] { Host, Guest, Other })
            {
                var state = server.CreateClientState(recipient);
                Assert.That(state.Movements.Count, Is.EqualTo(24));
                Assert.That(state.Movements.Count(m => m.Face.HasValue), Is.EqualTo(8));
                Assert.That(state.Movements.Where(m => m.NewOwner != recipient).All(m => !m.Face.HasValue), Is.True);
                Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state), out var decoded), Is.True);
                Assert.That(decoded.Movements.Where(m => m.Face.HasValue).All(m => m.Face.Value.OwnerId == recipient), Is.True);
            }
        }

        [Test]
        public void WireRejectsAnOpponentHandFaceHiddenInAMovement()
        {
            var clock = new Clock();
            using var server = Start(32, clock);
            var state = server.CreateClientState(Host);
            var leak = new VisibleCard(new CardInstanceId(999), "opponent-secret", Other, CardZone.InHand, CardDeckType.Door);
            var forged = new ClientMatchState(state.View, state.Seats, state.Phase, state.ActivePlayer,
                state.TurnNumber, 0, 0, movements: new[] { new CardMovementState(1, CardDeckType.Door,
                    CardZone.InDeck, CardZone.InHand, null, Other, leak) });
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(forged), out _), Is.False);
        }

        [Test]
        public void UnsupportedMonsterRemainsVisibleAndNeverAwardsAResult()
        {
            Assert.That(SingleMonsterRules.Supports(null), Is.False);
            var clock = new Clock();
            using var server = Start(1, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            Assert.That(server.TryKickOpenTheDoor(actor), Is.True);
            var state = server.CreateClientState(actor);
            Assert.That(state.Combat.Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(state.Combat.MonsterPower, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void AnotherPlayersFightDoesNotConsumeAPendingGenderCursePenalty()
        {
            var clock = new Clock();
            using var server = Start(32, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            Assert.That(actor, Is.Not.EqualTo(Other));
            Assert.That(server.TryApplyGenderCurse(Other), Is.True);
            Assert.That(server.TryKickOpenTheDoor(actor), Is.True);
            Assert.That(server.TryChooseCombatEscape(actor, server.CreateClientState(actor).Combat.EncounterId), Is.True);
            Refresh(server, clock, 10000);
            Assert.That(server.TryEndTurn(actor), Is.True);
            var state = server.CreateClientState(actor);
            if (state.Phase == TurnPhase.Charity)
            {
                var gifts = state.View.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand)
                    .Take(state.CharityExcess).Select(c => new MatchCardSelection(c.Id)).ToArray();
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Charity, cards: gifts)), Is.True);
            }
            Assert.That(server.CaptureCompletedTurn().Seats.Single(s => s.Id == Other.Value).PendingCombatPenalty, Is.EqualTo(-5));
        }

        [Test]
        public void SlimeReadsItsElfDisadvantageFromTheCatalogAndElfEscapeBonusApplies()
        {
            var clock = new Clock();
            using var server = Start(2235, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var elf = server.CreateClientState(actor).View.Cards.First(c => c.CardId == "base_elf");
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayIdentity, elf.Id)), Is.True);
            Assert.That(server.TryKickOpenTheDoor(actor), Is.True);
            var battle = server.CreateClientState(actor).Combat;
            Assert.That(battle.Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(battle.MonsterPower, Is.EqualTo(5));
            Assert.That(battle.EscapeModifier, Is.EqualTo(1));
        }

        [TestCase(false, 3)]
        [TestCase(true, 1)]
        public void RunningBootsContributeTheirStructuredEscapeEffectUnlessCursed(bool cursed, int modifier)
        {
            var clock = new Clock();
            using var server = Start(3134, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var boots = server.CreateClientState(actor).View.Cards.Single(c => c.CardId == "base_boots_of_running_really_fast");
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, boots.Id)), Is.True);
            if (cursed) Assert.That(server.TryApplyCursedThingy(boots.Id), Is.True);
            Assert.That(server.TryKickOpenTheDoor(actor), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.EscapeModifier, Is.EqualTo(modifier));
        }

        [TestCase(1, 1, false, false)]
        [TestCase(1, 1, true, true)]
        [TestCase(2, 1, false, true)]
        public void WarriorTieIsExplicit(int player, int monster, bool warrior, bool expected) =>
            Assert.That(new CombatState(1, Host, new CardInstanceId(1), CombatStage.Decision,
                player, monster, warrior, 0, 0, 1, 1).CanWin, Is.EqualTo(expected));
    }
}
