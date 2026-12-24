using System;
using System.Collections.Generic;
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
    public sealed class Paket15GarageSaleTests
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

        private static CardInstance Place(CardDeckEngine deck, Func<CardDefinition, bool> predicate,
            CardZone zone, PlayerId? owner, HashSet<CardInstanceId> exclude = null)
        {
            CardInstance card = deck.Cards.First(c => (exclude == null || !exclude.Contains(c.Id)) && predicate(c.Definition));
            ForceZone(deck, card, zone, owner);
            return card;
        }

        [Test]
        public void GarageSaleDiscardsOwnedItemAndTakesUpToTwoCheaperOrEqualDiscardItems()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();

            CardInstance garage = Place(deck, d => d.SpecialHandlerId == "garage_sale", CardZone.InHand, actor, used);
            used.Add(garage.Id);
            CardInstance sacrifice = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value >= 400, CardZone.InHand, actor, used);
            used.Add(sacrifice.Id);
            int maxGold = sacrifice.Definition.GoldValue.Value;
            CardInstance pick1 = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value <= maxGold, CardZone.InDiscard, null, used);
            used.Add(pick1.Id);
            CardInstance pick2 = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value <= maxGold, CardZone.InDiscard, null, used);

            var cmd = new MatchCommand(MatchCommandKind.PlayGarageSale, garage.Id, sacrifice.Id,
                cards: new[] { new MatchCardSelection(pick1.Id), new MatchCardSelection(pick2.Id) });
            byte[] encoded = MatchWireCodec.WriteCommand(cmd, 1, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(encoded, Seats, out MatchCommand decoded, out _), Is.True);
            Assert.That(decoded.Kind, Is.EqualTo(MatchCommandKind.PlayGarageSale));
            Assert.That(decoded.Cards.Count, Is.EqualTo(2));

            Assert.That(server.TryApplyCommand(actor, decoded), Is.True);
            Assert.That(garage.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(sacrifice.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(pick1.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(pick1.OwnerId, Is.EqualTo(actor));
            Assert.That(pick2.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(pick2.OwnerId, Is.EqualTo(actor));
        }

        [Test]
        public void GarageSaleRejectsDiscardItemMoreExpensiveThanSacrificedItem()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();

            CardInstance garage = Place(deck, d => d.SpecialHandlerId == "garage_sale", CardZone.InHand, actor, used);
            used.Add(garage.Id);
            CardInstance cheap = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value <= 200, CardZone.InHand, actor, used);
            used.Add(cheap.Id);
            CardInstance expensive = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value >= 500, CardZone.InDiscard, null, used);

            var cmd = new MatchCommand(MatchCommandKind.PlayGarageSale, garage.Id, cheap.Id,
                cards: new[] { new MatchCardSelection(expensive.Id) });
            Assert.That(server.TryApplyCommand(actor, cmd), Is.False);
            Assert.That(garage.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(cheap.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(expensive.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void GarageSaleRejectsMoreThanTwoDiscardItemsOrCursedSacrifice()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();

            CardInstance garage = Place(deck, d => d.SpecialHandlerId == "garage_sale", CardZone.InHand, actor, used);
            used.Add(garage.Id);
            CardInstance sac = Place(deck, d => d.Category == CardCategory.Equipment && d.GoldValue.HasValue && d.GoldValue.Value >= 400 &&
                d.Restrictions.AllowedRaces.Count == 0 && d.Restrictions.AllowedClasses.Count == 0 &&
                string.IsNullOrEmpty(d.Restrictions.RequiredGender) && d.OverlaySlot == CardOverlaySlot.None, CardZone.InHand, actor, used);
            used.Add(sac.Id);
            int maxGold = sac.Definition.GoldValue.Value;
            CardInstance p1 = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value <= maxGold, CardZone.InDiscard, null, used);
            used.Add(p1.Id);
            CardInstance p2 = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value <= maxGold, CardZone.InDiscard, null, used);
            used.Add(p2.Id);
            CardInstance p3 = Place(deck, d => d.GoldValue.HasValue && d.GoldValue.Value <= maxGold, CardZone.InDiscard, null, used);

            // 3 picks rejected
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGarageSale, garage.Id, sac.Id,
                cards: new[] { new MatchCardSelection(p1.Id), new MatchCardSelection(p2.Id), new MatchCardSelection(p3.Id) })), Is.False);

            // Cursed sacrifice rejected
            Assert.That(server.TryEquipItem(actor, sac.Id), Is.True);
            Assert.That(server.TryApplyCursedThingy(sac.Id), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGarageSale, garage.Id, sac.Id,
                cards: new[] { new MatchCardSelection(p1.Id) })), Is.False);
        }

        [Test]
        public void GarageSaleAllowsSacrificingEquippedItemAndTakingZeroWhenDiscardEmpty()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();

            CardInstance garage = Place(deck, d => d.SpecialHandlerId == "garage_sale", CardZone.InHand, actor, used);
            used.Add(garage.Id);
            CardInstance equipped = Place(deck, d => d.Category == CardCategory.Equipment && d.GoldValue.HasValue &&
                d.Restrictions.AllowedRaces.Count == 0 && d.Restrictions.AllowedClasses.Count == 0 &&
                string.IsNullOrEmpty(d.Restrictions.RequiredGender) && d.OverlaySlot == CardOverlaySlot.None, CardZone.InHand, actor, used);
            Assert.That(server.TryEquipItem(actor, equipped.Id), Is.True);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGarageSale, garage.Id, equipped.Id)), Is.True);
            Assert.That(garage.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(equipped.Zone, Is.EqualTo(CardZone.InDiscard));
        }
    }
}
