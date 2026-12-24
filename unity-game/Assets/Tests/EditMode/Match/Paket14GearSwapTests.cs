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
    public sealed class Paket14GearSwapTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 21);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer Start(ulong seed, Clock clock)
        {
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

        private static CardInstance PlaceInHand(CardDeckEngine deck, PlayerId owner, Func<CardDefinition, bool> predicate,
            HashSet<CardInstanceId> exclude = null)
        {
            CardInstance card = deck.Cards.First(c => (exclude == null || !exclude.Contains(c.Id)) && predicate(c.Definition));
            ForceZone(deck, card, CardZone.InHand, owner);
            return card;
        }

        private static bool Unrestricted(CardDefinition d) =>
            d.Category == CardCategory.Equipment &&
            d.OverlaySlot == CardOverlaySlot.None &&
            d.Restrictions.AllowedRaces.Count == 0 &&
            d.Restrictions.ForbiddenRaces.Count == 0 &&
            d.Restrictions.AllowedClasses.Count == 0 &&
            d.Restrictions.ForbiddenClasses.Count == 0 &&
            string.IsNullOrEmpty(d.Restrictions.RequiredGender);

        [Test]
        public void EquippedItemCanBeStowedToBackpackAndReEquippedRepeatedly()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance item = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Head);

            Assert.That(server.TryEquipItem(actor, item.Id), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.Equipped));

            Assert.That(server.TryStowEquipment(actor, item.Id), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.InBackpack));

            Assert.That(server.TryEquipItem(actor, item.Id), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.Equipped));

            Assert.That(server.TryStowEquipment(actor, item.Id), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.InBackpack));

            Assert.That(server.TryEquipItem(actor, item.Id), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void EquippingFromBackpackAutoSwapsOccupiedSingleSlotItemToBackpack()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();
            CardInstance helm1 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Head && !d.IsBig, used);
            used.Add(helm1.Id);
            CardInstance helm2 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Head && !d.IsBig && d.CardId != helm1.Definition.CardId, used);

            Assert.That(server.TryEquipItem(actor, helm1.Id), Is.True);
            Assert.That(server.TryStowEquipment(actor, helm2.Id), Is.True);
            Assert.That(helm2.Zone, Is.EqualTo(CardZone.InBackpack));

            // Equip helm2 directly while helm1 is worn -> helm1 auto-moves to backpack
            Assert.That(server.TryEquipItem(actor, helm2.Id), Is.True);
            Assert.That(helm2.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(helm1.Zone, Is.EqualTo(CardZone.InBackpack));

            // Swap back freely
            Assert.That(server.TryEquipItem(actor, helm1.Id), Is.True);
            Assert.That(helm1.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(helm2.Zone, Is.EqualTo(CardZone.InBackpack));
        }

        [Test]
        public void EquippingTwoHandedWeaponAutoSwapsTwoOneHandedWeaponsToBackpack()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();
            CardInstance h1a = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Hand1 && !d.IsBig, used);
            used.Add(h1a.Id);
            CardInstance h1b = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Hand1 && !d.IsBig && d.CardId != h1a.Definition.CardId, used);
            used.Add(h1b.Id);
            CardInstance h2 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Hand2 && !d.IsBig, used);

            Assert.That(server.TryEquipItem(actor, h1a.Id), Is.True);
            Assert.That(server.TryEquipItem(actor, h1b.Id), Is.True);
            Assert.That(server.TryStowEquipment(actor, h2.Id), Is.True);

            Assert.That(server.TryEquipItem(actor, h2.Id), Is.True);
            Assert.That(h2.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(h1a.Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(h1b.Zone, Is.EqualTo(CardZone.InBackpack));
        }

        [Test]
        public void EquippingBigItemAutoSwapsPreviousBigItemForNonDwarf()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();
            CardInstance big1 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.IsBig && d.CountsTowardBigLimit, used);
            used.Add(big1.Id);
            CardInstance big2 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.IsBig && d.CountsTowardBigLimit && d.CardId != big1.Definition.CardId, used);

            Assert.That(server.TryEquipItem(actor, big1.Id), Is.True);
            Assert.That(server.TryStowEquipment(actor, big2.Id), Is.True);
            Assert.That(server.TryEquipItem(actor, big2.Id), Is.True);
            Assert.That(big2.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(big1.Zone, Is.EqualTo(CardZone.InBackpack));
        }

        [Test]
        public void CursedEquippedItemCannotBeStowedOrAutoSwapped()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();
            CardInstance helm1 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Head && !d.IsBig, used);
            used.Add(helm1.Id);
            CardInstance helm2 = PlaceInHand(deck, actor, d => Unrestricted(d) && d.Slot == CardSlot.Head && !d.IsBig && d.CardId != helm1.Definition.CardId, used);

            Assert.That(server.TryEquipItem(actor, helm1.Id), Is.True);
            Assert.That(server.TryStowEquipment(actor, helm2.Id), Is.True);
            Assert.That(server.TryApplyCursedThingy(helm1.Id), Is.True);

            Assert.That(server.TryStowEquipment(actor, helm1.Id), Is.False);
            Assert.That(server.TryEquipItem(actor, helm2.Id), Is.False);
            Assert.That(helm1.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(helm2.Zone, Is.EqualTo(CardZone.InBackpack));
        }
    }
}
