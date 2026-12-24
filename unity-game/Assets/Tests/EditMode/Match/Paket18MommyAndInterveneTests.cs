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
    public sealed class Paket18MommyAndInterveneTests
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

        private static MatchServer StartWithDeliBalta(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            Assert.That(server.Lobby.TrySetRules(Host,
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static void ForceZone(CardDeckEngine deck, CardInstance card, CardZone zone, PlayerId? owner)
        {
            if (card.Zone == CardZone.InDeck)
            {
                var pileField = typeof(CardDeckEngine).GetField(
                    card.DeckType == CardDeckType.Door ? "_doorDeck" : "_treasureDeck",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (pileField != null)
                {
                    var pile = pileField.GetValue(deck);
                    var list = (List<CardInstanceId>)pile.GetType().GetField("_cards", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pile);
                    list?.Remove(card.Id);
                }
            }
            typeof(CardInstance).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(card, new object[] { zone, owner, card.Definition });
        }

        private static CardInstance StartCombatWith(MatchServer server, CardDeckEngine deck, PlayerId actor,
            Func<CardDefinition, bool> monsterPredicate)
        {
            CardInstance monster = deck.Cards.First(c => monsterPredicate(c.Definition));
            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(Munchkin.Core.Turn.TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            ForceZone(deck, monster, CardZone.InCombat, null);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });
            return monster;
        }

        [Test]
        public void Mommy_PlaysOnLevel5OrLessMonster_AddsPlus10TwinAndCancelsVictory()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            var monster = StartCombatWith(server, deck, actor, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 99) == 2);
            var combatBefore = server.CreateClientState(actor).Combat;
            Assert.That(combatBefore.MonsterPower, Is.EqualTo(2));

            // Boost actor to win easily
            var ch = ((Dictionary<PlayerId, Munchkin.Core.Character.CharacterState>)typeof(MatchServer)
                .GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server))[actor];
            ch.SetResolvedLevel(5);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: combatBefore.EncounterId)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));

            // Opponent plays Ana Yüreği (+12)
            CardInstance mommy = deck.Cards.First(c => c.Definition.SpecialHandlerId == "mommy_spawn_twin_plus_10");
            ForceZone(deck, mommy, CardZone.InHand, opponent);
            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.PlayCombatCard, mommy.Id, value: 1)), Is.True);

            var combatAfter = server.CreateClientState(actor).Combat;
            Assert.That(combatAfter.MonsterPower, Is.EqualTo(14)); // 2 + (2 + 10)
            Assert.That(combatAfter.Stage, Is.EqualTo(CombatStage.Decision)); // Victory cancelled!
            Assert.That(combatAfter.Levels, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void Mommy_RejectsLevel6OrHigherNonBabyMonster()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            StartCombatWith(server, deck, actor, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) >= 8);
            CardInstance mommy = deck.Cards.First(c => c.Definition.SpecialHandlerId == "mommy_spawn_twin_plus_10");
            ForceZone(deck, mommy, CardZone.InHand, opponent);

            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.PlayCombatCard, mommy.Id, value: 1)), Is.False);
            Assert.That(mommy.Zone, Is.EqualTo(CardZone.InHand));
        }

        [Test]
        public void Mate_DoublesMonsterPowerAndCancelsVictory()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            StartCombatWith(server, deck, actor, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2);
            var ch = ((Dictionary<PlayerId, Munchkin.Core.Character.CharacterState>)typeof(MatchServer)
                .GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server))[actor];
            ch.SetResolvedLevel(3);
            int enc = server.CreateClientState(actor).Combat.EncounterId;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: enc)), Is.True);

            CardInstance mate = deck.Cards.First(c => c.Definition.SpecialHandlerId == "mate_clone_monster");
            ForceZone(deck, mate, CardZone.InHand, opponent);
            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.PlayCombatCard, mate.Id, value: 1)), Is.True);

            var combatAfter = server.CreateClientState(actor).Combat;
            Assert.That(combatAfter.MonsterPower, Is.EqualTo(4)); // 2 + 2
            Assert.That(combatAfter.Stage, Is.EqualTo(CombatStage.Decision));
        }

        [Test]
        public void RespondCombatVictory_Intervene_RefreshesReactionWindow()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            StartCombatWith(server, deck, actor, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 99) == 1);
            var ch = ((Dictionary<PlayerId, Munchkin.Core.Character.CharacterState>)typeof(MatchServer)
                .GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server))[actor];
            ch.SetResolvedLevel(5);
            int enc = server.CreateClientState(actor).Combat.EncounterId;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: enc)), Is.True);

            clock.CurrentTicks += 5000;
            long before = server.ReactionRemainingMilliseconds;
            Assert.That(before, Is.EqualTo(15000));

            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 1)), Is.True);
            Assert.That(server.ReactionRemainingMilliseconds, Is.GreaterThan(before));
        }
    }
}
