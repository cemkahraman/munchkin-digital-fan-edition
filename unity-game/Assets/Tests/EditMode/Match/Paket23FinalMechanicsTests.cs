using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket23FinalMechanicsTests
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

        private static MatchServer StartLocalWithBots(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            LobbySessionStateTests.Ready(server.Lobby, Host);
            Assert.That(server.Lobby.TryAddBot(Host, Guest, "Bot 1", LobbyGender.Female, 1), Is.True);
            Assert.That(server.Lobby.TryAddBot(Host, Other, "Bot 2", LobbyGender.Male, 2), Is.True);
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

        [Test]
        public void LethalMonsterBadStuff_TriggersRealDeathAndCorpseLooting()
        {
            var clock = new Clock();
            using var server = StartLocalWithBots(236, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            CardInstance eq = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment);
            ForceZone(deck, eq, CardZone.Equipped, actor);

            CardInstance golem = deck.Cards.First(c => c.Definition.CardId == "base_stoned_golem");
            var turn = (TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine).GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine).GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            ForceZone(deck, golem, CardZone.InCombat, null);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });

            // Invoke ApplySingleMonsterBadStuff directly to test the lethal branch deterministically
            bool applied = (bool)typeof(MatchServer)
                .GetMethod("ApplySingleMonsterBadStuff", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, null);
            Assert.That(applied, Is.True);
            Assert.That(server.IsAwaitingRespawn(actor), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.DeathLooting));
        }

        [Test]
        public void LocalBot_AutomaticallyPicksDeathLoot_WhenHumanDies()
        {
            var clock = new Clock();
            using var server = StartLocalWithBots(237, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            CardInstance eq1 = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment);
            ForceZone(deck, eq1, CardZone.Equipped, actor);

            CardInstance golem = deck.Cards.First(c => c.Definition.CardId == "base_stoned_golem");
            var turn = (TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine).GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine).GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            ForceZone(deck, golem, CardZone.InCombat, null);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });

            typeof(MatchServer).GetMethod("ApplySingleMonsterBadStuff", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, null);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.DeathLooting));

            int steps = 0;
            int botPicks = 0;
            while (server.CurrentTurnPhase == TurnPhase.DeathLooting && steps++ < 10)
            {
                if (server.TryStepLocalBot())
                {
                    botPicks++;
                    continue;
                }
                var humanChoices = server.GetDeathLootChoices(Host);
                Assert.That(humanChoices.Count, Is.GreaterThan(0));
                Assert.That(server.TryTakeDeathLoot(Host, humanChoices[0]), Is.True);
            }

            Assert.That(botPicks, Is.GreaterThan(0));
            Assert.That(server.CurrentTurnPhase, Is.Not.EqualTo(TurnPhase.DeathLooting));
        }
    }
}
