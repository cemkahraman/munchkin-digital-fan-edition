using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket23GPitbullAndCrawlingHandTests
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

        private static CardInstance StartCombatWith(MatchServer server, CardDeckEngine deck, string monsterCardId)
        {
            CardInstance monster = deck.Cards.First(c => c.Definition.CardId == monsterCardId);
            var turn = (TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            ForceZone(deck, monster, CardZone.InCombat, null);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });
            return monster;
        }

        [TestCase("base_eleven_foot_pole", CardZone.Equipped, 401UL)]
        [TestCase("base_staff_of_napalm", CardZone.InBackpack, 402UL)]
        [TestCase("base_wand_of_dowsing", CardZone.InHand, 403UL)]
        public void Pitbull_AcceptsPoleAndWand_FromEquippedBackpackOrHand(string itemCardId, CardZone startZone, ulong seed)
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(seed, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance item = deck.Cards.First(c => c.Definition.CardId == itemCardId);
            ForceZone(deck, item, startZone, actor);
            StartCombatWith(server, deck, "base_pit_bull");

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, item.Id,
                value: (int)ClassAbilityKind.MonsterSpecialAction)), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void Pitbull_RejectsNonPoleWeapon()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(404, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance sword = deck.Cards.First(c => c.Definition.CardId == "base_broad_sword");
            CardInstance shield = deck.Cards.First(c => c.Definition.CardId == "base_shield_of_ubiquity");
            ForceZone(deck, sword, CardZone.Equipped, actor);
            ForceZone(deck, shield, CardZone.InHand, actor);
            StartCombatWith(server, deck, "base_pit_bull");

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, sword.Id,
                value: (int)ClassAbilityKind.MonsterSpecialAction)), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, shield.Id,
                value: (int)ClassAbilityKind.MonsterSpecialAction)), Is.False);
            Assert.That(sword.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(shield.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
        }

        [Test]
        public void CrawlingHand_WishingRing_CanStillCancelCurseOrTransform()
        {
            // Transform via PlayCombatCard
            var clock1 = new Clock();
            using var server1 = StartWithDeliBalta(405, clock1);
            var deck1 = GetDeck(server1);
            PlayerId actor1 = server1.ActiveTurnPlayer.Value;
            int gearBefore = server1.GetTotalGearBonus(actor1);
            CardInstance ch1 = StartCombatWith(server1, deck1, "db_crawling_hand");
            CardInstance ring1 = deck1.Cards.First(c => c.Definition.SpecialHandlerId == "cancel_any_curse");
            ForceZone(deck1, ring1, CardZone.InHand, actor1);

            Assert.That(server1.TryApplyCommand(actor1, new MatchCommand(MatchCommandKind.PlayCombatCard, ring1.Id, value: 0)), Is.True);
            Assert.That(ch1.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(ring1.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server1.GetTotalGearBonus(actor1), Is.EqualTo(gearBefore + 3));

            // Cancel curse via PlaySpecialCard without transforming Crawling Hand
            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(406, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            CardInstance ch2 = StartCombatWith(server2, deck2, "db_crawling_hand");
            CardInstance ring2 = deck2.Cards.First(c => c.Definition.SpecialHandlerId == "cancel_any_curse");
            ForceZone(deck2, ring2, CardZone.InHand, actor2);
            var chickenSet = (HashSet<PlayerId>)typeof(MatchServer)
                .GetField("_chickenOnHead", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server2);
            chickenSet.Add(actor2);

            Assert.That(server2.TryApplyCommand(actor2, new MatchCommand(MatchCommandKind.PlaySpecialCard, ring2.Id, target: actor2)), Is.True);
            Assert.That(ring2.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(ch2.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(chickenSet.Contains(actor2), Is.False);
        }
    }
}
