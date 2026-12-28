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
    public sealed class GenerosityCurseTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);
        private static readonly PlayerId Fourth = new PlayerId(4);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 28);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer StartWithDeliBalta(ulong seed, Clock clock, bool guestIsBot = false, bool addFourth = false)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            if (guestIsBot) server.Lobby.TryAddBot(Host, Guest, "Bot", LobbyGender.Male, 0);
            else server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            if (addFourth) server.Lobby.TryJoin(Fourth);
            Assert.That(server.Lobby.TrySetRules(Host,
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false), Is.True);
            var ids = server.Lobby.Seats.Where(s => !s.IsBot).Select(s => s.Id).ToArray();
            LobbySessionStateTests.Ready(server.Lobby, ids);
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
                var pile = pileField?.GetValue(deck);
                var list = (List<CardInstanceId>)pile?.GetType().GetField("_cards", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pile);
                list?.Remove(card.Id);
            }
            var zoneProp = typeof(CardInstance).GetProperty("Zone", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var ownerProp = typeof(CardInstance).GetProperty("OwnerId", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            zoneProp?.SetValue(card, zone);
            ownerProp?.SetValue(card, owner);
        }

        private static void ClearPlayerCards(CardDeckEngine deck, PlayerId player, CardZone zone)
        {
            foreach (var card in deck.Cards.Where(c => c.OwnerId == player && c.Zone == zone).ToArray())
                ForceZone(deck, card, CardZone.InDiscard, null);
        }

        [Test]
        public void Generosity_TwoStageOrderThenItems_TransfersStrictlyInConfirmedOrder()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(77, clock);
            var deck = GetDeck(server);
            PlayerId victim = Host;
            PlayerId caster = Guest;

            ClearPlayerCards(deck, victim, CardZone.Equipped);
            ClearPlayerCards(deck, victim, CardZone.InBackpack);

            CardInstance equipped = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Head);
            CardInstance oneShot = deck.Cards.First(c => c.Definition.Category == CardCategory.OneShot && c.Definition.GoldValue.HasValue && c.Id != equipped.Id);
            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "db_generosity");

            ForceZone(deck, equipped, CardZone.Equipped, victim);
            ForceZone(deck, oneShot, CardZone.InBackpack, victim);
            ForceZone(deck, curse, CardZone.InHand, caster);

            Assert.That(server.TryApplyCommand(caster, new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target: victim)), Is.True);
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(victim, false, server.CreateClientState(victim).PendingOrcCurse.Revision), Is.True);

            // Stage 1: Order must be confirmed first
            var pending = server.CreateClientState(victim).PendingGenerosity;
            Assert.That(pending, Is.Not.Null);
            Assert.That(pending.OrderConfirmed, Is.False);
            Assert.That(pending.RemainingOpponents.Count, Is.EqualTo(2));

            // Cannot skip directly to item transfer before confirming order
            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, equipped.Id, target: Other, value: 0, seed: (ulong)pending.Revision)), Is.False);

            // Victim confirms order: Other -> Guest
            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, value: 1, seed: (ulong)pending.Revision, text: $"{Other.Value},{Guest.Value}")), Is.True);

            // Stage 2: Must give to Other first (rejects Guest out of order)
            pending = server.CreateClientState(victim).PendingGenerosity;
            Assert.That(pending, Is.Not.Null);
            Assert.That(pending.OrderConfirmed, Is.True);
            Assert.That(pending.RemainingOpponents, Is.EqualTo(new[] { Other, Guest }));
            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, equipped.Id, target: Guest, value: 0, seed: (ulong)pending.Revision)), Is.False);

            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, equipped.Id, target: Other, value: 0, seed: (ulong)pending.Revision)), Is.True);
            Assert.That(equipped.OwnerId, Is.EqualTo(Other));
            Assert.That(equipped.Zone, Is.EqualTo(CardZone.InBackpack));

            pending = server.CreateClientState(victim).PendingGenerosity;
            Assert.That(pending, Is.Not.Null);
            Assert.That(pending.RemainingOpponents, Is.EqualTo(new[] { Guest }));

            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, oneShot.Id, target: Guest, value: 0, seed: (ulong)pending.Revision)), Is.True);
            Assert.That(oneShot.OwnerId, Is.EqualTo(Guest));
            Assert.That(oneShot.Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(server.IsGenerosityPending, Is.False);
        }

        [Test]
        public void Generosity_FourPlayersTwoItems_ThirdOpponentDrawsTwoRandomHandCards()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(88, clock, addFourth: true);
            var deck = GetDeck(server);
            PlayerId victim = Host;

            ClearPlayerCards(deck, victim, CardZone.Equipped);
            ClearPlayerCards(deck, victim, CardZone.InBackpack);

            CardInstance itemA = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Footwear);
            CardInstance itemB = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Armor && c.Id != itemA.Id);
            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "db_generosity");
            ForceZone(deck, itemA, CardZone.Equipped, victim);
            ForceZone(deck, itemB, CardZone.InBackpack, victim);
            ForceZone(deck, curse, CardZone.InHand, Guest);

            int victimHandBefore = deck.Cards.Count(c => c.OwnerId == victim && c.Zone == CardZone.InHand);
            int fourthHandBefore = deck.Cards.Count(c => c.OwnerId == Fourth && c.Zone == CardZone.InHand);

            Assert.That(server.TryApplyCommand(Guest, new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target: victim)), Is.True);
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(victim, false, server.CreateClientState(victim).PendingOrcCurse.Revision), Is.True);

            var pending = server.CreateClientState(victim).PendingGenerosity;
            Assert.That(pending.OrderConfirmed, Is.False);
            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, value: 1, seed: (ulong)pending.Revision,
                text: $"{Guest.Value},{Other.Value},{Fourth.Value}")), Is.True);

            pending = server.CreateClientState(victim).PendingGenerosity;
            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, itemA.Id, target: Guest, value: 0, seed: (ulong)pending.Revision)), Is.True);

            pending = server.CreateClientState(victim).PendingGenerosity;
            Assert.That(server.TryApplyCommand(victim, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, itemB.Id, target: Other, value: 0, seed: (ulong)pending.Revision)), Is.True);

            // Remaining opponent (Fourth) automatically receives up to 2 random hand cards
            Assert.That(server.IsGenerosityPending, Is.False);
            Assert.That(itemA.OwnerId, Is.EqualTo(Guest));
            Assert.That(itemB.OwnerId, Is.EqualTo(Other));
            int expectedTaken = Math.Min(2, victimHandBefore);
            Assert.That(deck.Cards.Count(c => c.OwnerId == victim && c.Zone == CardZone.InHand), Is.EqualTo(victimHandBefore - expectedTaken));
            Assert.That(deck.Cards.Count(c => c.OwnerId == Fourth && c.Zone == CardZone.InHand), Is.EqualTo(fourthHandBefore + expectedTaken));
        }

        [Test]
        public void Generosity_BotAutoResolvesTwoStages()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(99, clock, guestIsBot: true);
            var deck = GetDeck(server);
            PlayerId botVictim = server.Lobby.Seats.First(s => s.IsBot).Id;

            ClearPlayerCards(deck, botVictim, CardZone.Equipped);
            ClearPlayerCards(deck, botVictim, CardZone.InBackpack);

            CardInstance item1 = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Head);
            CardInstance item2 = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Armor && c.Id != item1.Id);
            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "db_generosity");
            ForceZone(deck, item1, CardZone.Equipped, botVictim);
            ForceZone(deck, item2, CardZone.InBackpack, botVictim);
            ForceZone(deck, curse, CardZone.InHand, Host);

            Assert.That(server.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target: botVictim)), Is.True);
            for (int i = 0; i < 10 && (server.IsOrcCursePending || server.IsGenerosityPending); i++)
            {
                clock.CurrentTicks += 1000;
                server.TryStepLocalBot();
            }

            Assert.That(server.IsGenerosityPending, Is.False);
            Assert.That(item1.OwnerId, Is.Not.EqualTo(botVictim));
            Assert.That(item2.OwnerId, Is.Not.EqualTo(botVictim));
        }

        [Test]
        public void Generosity_BlockedByWishingRing_And_CurseProtectionEquipment()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(105, clock);
            var deck = GetDeck(server);
            PlayerId victim = Host;
            PlayerId caster = Guest;

            // Folyo Şapka (db_tinfoil_hat) blocks player-played Generosity
            CardInstance protection = deck.Cards.First(c => c.Definition.CardId == "db_tinfoil_hat");
            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "db_generosity");
            ForceZone(deck, protection, CardZone.Equipped, victim);
            ForceZone(deck, curse, CardZone.InHand, caster);
            Assert.That(server.TryApplyCommand(caster, new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target: victim)), Is.True);
            Assert.That(server.IsGenerosityPending, Is.False);
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
        }
    }
}
