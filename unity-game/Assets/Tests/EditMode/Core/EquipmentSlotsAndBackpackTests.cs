using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;
using static Munchkin.Tests.EditMode.Core.CharacterTestDeck;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class EquipmentSlotsAndBackpackTests
    {
        [Test]
        public void SwapValidatesBeforeEitherMoveAndPublishesOnlyCommittedLoadout()
        {
            var fixture = new CharacterTestDeck(Item("head", CardSlot.Head), Item("helm", CardSlot.Head),
                Item("sword", CardSlot.Hand2), Item("dagger", CardSlot.Hand1));
            Equip(fixture, "head", "sword");
            var service = fixture.Equipment;
            var turn = fixture.Turn;
            var state = fixture.State;
            var sword = fixture.Card("sword");
            var dagger = fixture.Card("dagger");
            var helm = fixture.Card("helm");
            Assert.That(service.TryEquip(state, dagger.Id, in turn), Is.False);
            Assert.That(service.TryStow(state, dagger.Id, in turn), Is.True);
            Assert.That(service.TrySwapEquippedItem(state, sword.Id, helm.Id, in turn), Is.False);
            Assert.That(sword.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(helm.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(dagger.Zone, Is.EqualTo(CardZone.InBackpack));

            int events = 0;
            fixture.Events.Subscribe((in CardOwnershipOrZoneChangedEvent change) =>
            {
                events++;
                Assert.That(sword.Zone, Is.EqualTo(CardZone.InBackpack));
                Assert.That(dagger.Zone, Is.EqualTo(CardZone.Equipped));
            });
            Assert.That(service.TrySwapEquippedItem(state, sword.Id, dagger.Id, in turn), Is.True);
            Assert.That(events, Is.EqualTo(2));
        }

        [Test]
        public void BigItemsCanBeStowedAndRaceLossRequiresAChoiceDuringCombat()
        {
            var fixture = new CharacterTestDeck(
                new CardDefinition("dwarf", "base_game", CardDeckType.Door, CardCategory.Race,
                    specialHandlerId: "race_dwarf"),
                Item("helmet", CardSlot.Head, isBig: true),
                Item("armor", CardSlot.Armor, isBig: true),
                Item("boots", CardSlot.Footwear, isBig: true),
                Item("cow", CardSlot.None, isBig: true, countsTowardBig: false),
                new CardDefinition("potion", "base_game", CardDeckType.Treasure, CardCategory.OneShot));
            var state = fixture.State;
            var turn = fixture.Turn;
            Equip(fixture, "helmet", "cow");
            Assert.That(fixture.Equipment.TryStow(state, fixture.Card("potion").Id, in turn), Is.False);
            Assert.That(fixture.Equipment.TryStow(state, fixture.Card("armor").Id, in turn), Is.True);
            var charity = new CharacterActionContext(state.Id, TurnPhase.Charity);
            Assert.That(fixture.Equipment.TryStow(state, fixture.Card("boots").Id, in charity), Is.False);
            Assert.That(fixture.Identity.TryPlay(state, fixture.Card("dwarf").Id, in turn), Is.True);
            Equip(fixture, "armor", "boots");
            var combat = new CharacterActionContext(state.Id, TurnPhase.CombatSubflow);
            Assert.That(fixture.Identity.TryRemove(state, fixture.Card("dwarf").Id, in combat, forced: true), Is.True);
            Assert.That(fixture.Equipment.NeedsBigItemChoice(state), Is.True);
            Assert.That(fixture.Equipment.TryResolveBigItemChoice(state, fixture.Card("armor").Id), Is.True);
            Assert.That(fixture.Equipment.NeedsBigItemChoice(state), Is.False);
            Assert.That(fixture.Card("helmet").Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(fixture.Card("boots").Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(fixture.Card("cow").Zone, Is.EqualTo(CardZone.Equipped));
        }

        [TestCase(4, false, TurnPhase.StartOfTurnPrep, true, true, false)]
        [TestCase(5, false, TurnPhase.StartOfTurnPrep, true, true, false)]
        [TestCase(5, true, TurnPhase.StartOfTurnPrep, true, true, false)]
        [TestCase(4, false, TurnPhase.CombatSubflow, true, true, false)]
        [TestCase(4, false, TurnPhase.StartOfTurnPrep, false, true, false)]
        [TestCase(4, false, TurnPhase.Charity, true, true, false)]
        [TestCase(4, false, TurnPhase.StartOfTurnPrep, true, false, false)]
        public void BackpackPickupAlwaysRejectsVoluntaryReturnToHand(int fill, bool dwarf, TurnPhase phase,
            bool ownTurn, bool alive, bool expected)
        {
            var items = Enumerable.Range(1, fill).Select(i => Item("filler" + i, CardSlot.None))
                .Append(Item("helm", CardSlot.Head));
            if (dwarf)
                items = items.Append(new CardDefinition("dwarf", "base_game", CardDeckType.Door, CardCategory.Race,
                    specialHandlerId: "race_dwarf"));
            var fixture = new CharacterTestDeck(items.ToArray());
            var state = fixture.State;
            var setup = fixture.Turn;
            if (dwarf)
                Assert.That(fixture.Identity.TryPlay(state, fixture.Card("dwarf").Id, in setup), Is.True);

            var helm = fixture.Card("helm");
            Assert.That(fixture.Equipment.TryStow(state, helm.Id, in setup), Is.True);
            var context = new CharacterActionContext(ownTurn ? state.Id : new PlayerId(2), phase, alive);
            Assert.That(fixture.Equipment.TryPickupBackpack(state, helm.Id, in context), Is.EqualTo(expected));
            Assert.That(helm.Zone, Is.EqualTo(expected ? CardZone.InHand : CardZone.InBackpack));
        }

        [Test]
        public void OverlayFollowsItsBaseAndHandCapacityLossPermitsForcedFolding()
        {
            var fixture = new CharacterTestDeck(
                Item("head", CardSlot.Head), Item("overlay", CardSlot.Head, overlay: CardOverlaySlot.OverHead),
                Item("coat", CardSlot.None, handDelta: 2), Item("sword", CardSlot.Hand2),
                Item("dagger", CardSlot.Hand1));
            var state = fixture.State;
            var turn = fixture.Turn;
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("overlay").Id, in turn), Is.False);
            Equip(fixture, "head", "overlay", "coat", "sword", "dagger");

            var combat = new CharacterActionContext(state.Id, TurnPhase.CombatSubflow);
            Assert.That(fixture.Equipment.TryRemoveEquipped(state, fixture.Card("head").Id, in combat, true), Is.True);
            Assert.That(fixture.Card("overlay").Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(fixture.Equipment.TryRemoveEquipped(state, fixture.Card("coat").Id, in combat, true), Is.True);
            Assert.That(fixture.Equipment.NeedsHandChoice(state), Is.True);
            Assert.That(fixture.Equipment.TryResolveHandChoice(state, new[] { fixture.Card("dagger").Id }), Is.True);
            Assert.That(fixture.Equipment.NeedsHandChoice(state), Is.False);
            Assert.That(fixture.Card("dagger").Zone, Is.EqualTo(CardZone.InBackpack));
        }

        private static void Equip(CharacterTestDeck fixture, params string[] ids)
        {
            var turn = fixture.Turn;
            foreach (string id in ids)
                Assert.That(fixture.Equipment.TryEquip(fixture.State, fixture.Card(id).Id, in turn), Is.True, id);
        }
    }
}
