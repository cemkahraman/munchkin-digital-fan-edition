using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Cards;
using NUnit.Framework;
using static Munchkin.Tests.EditMode.Core.CharacterTestDeck;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class Paket2EquipmentAndTableRegionTests
    {
        [Test]
        public void KnightLightCanBeWornAloneAndSurvivesUnrelatedReconciliation()
        {
            var fixture = new CharacterTestDeck(Item("db_knight_light", CardSlot.Head, overlay: CardOverlaySlot.OverHead));
            var turn = fixture.Turn;
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("db_knight_light").Id, in turn), Is.True);
            fixture.Equipment.Reconcile(fixture.State);
            Assert.That(fixture.Card("db_knight_light").Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void KnightLightCanOverlayAHelmetButStillFollowsThatHelmetWhenItIsLost()
        {
            var fixture = new CharacterTestDeck(Item("helmet", CardSlot.Head),
                Item("db_knight_light", CardSlot.Head, overlay: CardOverlaySlot.OverHead));
            var turn = fixture.Turn;
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("helmet").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("db_knight_light").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryRemoveEquipped(fixture.State, fixture.Card("helmet").Id, in turn, forced: true), Is.True);
            Assert.That(fixture.Card("helmet").Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(fixture.Card("db_knight_light").Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void OtherOverlaysStillNeedTheirBaseAndDuplicateKnightLightsCannotBeWorn()
        {
            var other = Item("ordinary_overlay", CardSlot.Armor, overlay: CardOverlaySlot.OverArmor);
            var knight = Item("db_knight_light", CardSlot.Head, overlay: CardOverlaySlot.OverHead);
            Assert.That(EquipmentSlotValidator.Allows(new[] { other }, false), Is.False);
            Assert.That(EquipmentSlotValidator.Allows(new[] { knight, knight }, false), Is.False);
        }

        [Test]
        public void LosingTheRaceRequiredByTheBaseAlsoLosesTheAttachedKnightLight()
        {
            var fixture = new CharacterTestDeck(
                new CardDefinition("dwarf", "base_game", CardDeckType.Door, CardCategory.Race, specialHandlerId: "race_dwarf"),
                Item("helmet", CardSlot.Head, allowedRaces: new[] { "dwarf" }),
                Item("db_knight_light", CardSlot.Head, overlay: CardOverlaySlot.OverHead));
            var turn = fixture.Turn;
            Assert.That(fixture.Identity.TryPlay(fixture.State, fixture.Card("dwarf").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("helmet").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("db_knight_light").Id, in turn), Is.True);
            Assert.That(fixture.Identity.TryRemove(fixture.State, fixture.Card("dwarf").Id, in turn), Is.True);
            Assert.That(fixture.Card("helmet").Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(fixture.Card("db_knight_light").Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void AStolenBaseExplicitlyReleasesItsFormerOverlay()
        {
            var fixture = new CharacterTestDeck(Item("helmet", CardSlot.Head),
                Item("db_knight_light", CardSlot.Head, overlay: CardOverlaySlot.OverHead));
            var turn = fixture.Turn;
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("helmet").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card("db_knight_light").Id, in turn), Is.True);
            var formerBase = fixture.Card("helmet").Definition;
            Assert.That(fixture.Deck.TryMove(fixture.Card("helmet").Id, CardZone.InBackpack, new PlayerId(2), CardZoneChangeReason.Stolen), Is.True);
            Assert.That(fixture.Equipment.DiscardTransferredBaseOverlays(fixture.State, formerBase, CardZoneChangeReason.Stolen), Is.True);
            Assert.That(fixture.Card("db_knight_light").Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [TestCase(CardZone.Equipped)]
        [TestCase(CardZone.InBackpack)]
        public void PublicItemsCannotBeHiddenInTheOwnersHandThroughSingleOrBatchMoves(CardZone zone)
        {
            var fixture = new CharacterTestDeck(Item("item", CardSlot.None));
            var card = fixture.Card("item");
            Assert.That(fixture.Deck.TryMove(card.Id, zone, fixture.State.Id), Is.True);
            Assert.That(fixture.Deck.TryMove(card.Id, CardZone.InHand, fixture.State.Id), Is.False);
            Assert.That(fixture.Deck.TryMoveBatch(new[] { new CardZoneMove(card.Id, CardZone.InHand, fixture.State.Id) }), Is.False);
            Assert.That(card.Zone, Is.EqualTo(zone));
        }

        [Test]
        public void ATransferToAnotherPlayersHandIsStillAnExplicitCardEffect()
        {
            var fixture = new CharacterTestDeck(Item("item", CardSlot.None));
            var card = fixture.Card("item");
            Assert.That(fixture.Deck.TryMove(card.Id, CardZone.InBackpack, fixture.State.Id), Is.True);
            var recipient = new PlayerId(2);
            Assert.That(fixture.Deck.TryMove(card.Id, CardZone.InHand, recipient, CardZoneChangeReason.TradeDelivery), Is.True);
            Assert.That(card.OwnerId, Is.EqualTo(recipient));
            Assert.That(fixture.Deck.Cards.Count(c => c.OwnerId == recipient && c.Zone == CardZone.InHand), Is.EqualTo(1));
        }
    }
}
