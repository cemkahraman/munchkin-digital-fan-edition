using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class CharacterIdentityTests
    {
        [Test]
        public void IdentityCardsRequireModifiersAndReplacementDiscardsPreviousCards()
        {
            var fixture = new CharacterTestDeck(
                Identity("elf", CardCategory.Race, "race_elf"),
                Identity("dwarf", CardCategory.Race, "race_dwarf", copies: 2),
                Identity("half", CardCategory.Special, "half_breed"),
                Identity("halfling", CardCategory.Race, "race_halfling"),
                Identity("cleric", CardCategory.Class, "class_cleric"),
                Identity("wizard", CardCategory.Class, "class_wizard"),
                Identity("super", CardCategory.Special, "super_munchkin"));
            var state = fixture.State;
            var identity = fixture.Identity;
            var turn = fixture.Turn;
            var elf = fixture.Card("elf");
            var dwarf = fixture.Card("dwarf");
            var otherDwarf = fixture.Deck.Cards.Last(card => card.Definition.CardId == "dwarf");
            var half = fixture.Card("half");
            var halfling = fixture.Card("halfling");
            var cleric = fixture.Card("cleric");
            var wizard = fixture.Card("wizard");
            var super = fixture.Card("super");

            Assert.That(state.Gender, Is.EqualTo("female"));
            Assert.That(identity.TryPlay(state, half.Id, in turn), Is.False);
            Assert.That(identity.TryPlay(state, super.Id, in turn), Is.False);
            Assert.That(identity.TryPlay(state, elf.Id, in turn), Is.True);
            Assert.That(identity.TryPlay(state, dwarf.Id, in turn), Is.False);
            Assert.That(identity.TryPlay(state, half.Id, in turn), Is.True);
            Assert.That(identity.TryPlay(state, dwarf.Id, in turn), Is.True);
            Assert.That(identity.TryPlay(state, otherDwarf.Id, in turn, dwarf.Id), Is.False);
            Assert.That(identity.TryPlay(state, halfling.Id, in turn, elf.Id), Is.True);
            Assert.That(elf.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(identity.TryRemove(state, halfling.Id, in turn), Is.True);
            Assert.That(halfling.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(identity.TryRemove(state, dwarf.Id, in turn, forced: true), Is.True);
            Assert.That(half.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(state.Races.Count, Is.Zero);

            Assert.That(identity.TryPlay(state, cleric.Id, in turn), Is.True);
            Assert.That(identity.TryPlay(state, wizard.Id, in turn), Is.False);
            Assert.That(identity.TryPlay(state, super.Id, in turn), Is.True);
            Assert.That(identity.TryPlay(state, wizard.Id, in turn), Is.True);
            Assert.That(identity.TryRemove(state, cleric.Id, in turn), Is.True);
            Assert.That(identity.TryRemove(state, wizard.Id, in turn, forced: true), Is.True);
            Assert.That(super.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LosingHalfBreedRequiresChoiceAndReconcilesRemovedRaceEquipment(bool inCombat)
        {
            var fixture = new CharacterTestDeck(
                Identity("elf", CardCategory.Race, "race_elf"),
                Identity("dwarf", CardCategory.Race, "race_dwarf"),
                Identity("half", CardCategory.Special, "half_breed"),
                CharacterTestDeck.Item("dwarf-only", CardSlot.Hand1, allowedRaces: new[] { "dwarf" }));
            var turn = fixture.Turn;
            var state = fixture.State;
            Assert.That(fixture.Identity.TryPlay(state, fixture.Card("elf").Id, in turn), Is.True);
            Assert.That(fixture.Identity.TryPlay(state, fixture.Card("half").Id, in turn), Is.True);
            Assert.That(fixture.Identity.TryPlay(state, fixture.Card("dwarf").Id, in turn), Is.True);
            var item = fixture.Card("dwarf-only");
            Assert.That(fixture.Equipment.TryEquip(state, item.Id, in turn), Is.True);

            var phase = inCombat ? TurnPhase.CombatSubflow : TurnPhase.PostActionAndTradeGate;
            var context = new CharacterActionContext(state.Id, phase);
            if (inCombat)
                Assert.That(fixture.Identity.TryRemove(state, fixture.Card("half").Id, in context), Is.False);
            Assert.That(fixture.Identity.TryRemove(state, fixture.Card("half").Id, in context, true), Is.True);
            Assert.That(state.NeedsRaceChoice, Is.True);
            Assert.That(fixture.Identity.TryResolveIdentityChoice(state, fixture.Card("elf").Id), Is.True);
            Assert.That(state.NeedsRaceChoice, Is.False);
            Assert.That(fixture.Card("dwarf").Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(item.Zone, Is.EqualTo(CardZone.InBackpack));
        }

        [Test]
        public void SingleElfHalfBreedIgnoresDisadvantagesButNotWinningHelpLimit()
        {
            var fixture = new CharacterTestDeck(
                Identity("elf", CardCategory.Race, "race_elf"),
                Identity("half", CardCategory.Special, "half_breed"),
                CharacterTestDeck.Item("anti-elf", CardSlot.Head, forbiddenRaces: new[] { "elf" }));
            var state = fixture.State;
            var turn = fixture.Turn;
            fixture.Identity.TryPlay(state, fixture.Card("elf").Id, in turn);
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("anti-elf").Id, in turn), Is.False);
            fixture.Identity.TryPlay(state, fixture.Card("half").Id, in turn);
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("anti-elf").Id, in turn), Is.True);
            state.SetResolvedLevel(9);
            Assert.That(state.HasMonsterRaceDisadvantages, Is.False);
            Assert.That(state.CanOfferHelp(1), Is.False);
        }

        [Test]
        public void FakeBeardGrantsDwarfWeaponAndMonsterRecognitionWithoutDwarfLimits()
        {
            var fixture = new CharacterTestDeck(
                CharacterTestDeck.Item("beard", CardSlot.None, handler: "fake_beard_dwarf_weapons_and_monsters"),
                CharacterTestDeck.Item("weapon", CardSlot.Hand1, allowedRaces: new[] { "dwarf" }),
                CharacterTestDeck.Item("armor", CardSlot.Armor, isBig: true),
                CharacterTestDeck.Item("head", CardSlot.Head, isBig: true));
            var turn = fixture.Turn;
            var state = fixture.State;
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("weapon").Id, in turn), Is.False);
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("beard").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("weapon").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("armor").Id, in turn), Is.True);
            Assert.That(fixture.Equipment.TryEquip(state, fixture.Card("head").Id, in turn), Is.False);
            Assert.That(state.CountsAsDwarfForMonsters, Is.True);
            Assert.That(state.HandLimit, Is.EqualTo(5));
        }

        [Test]
        public void OrcCancellationRequiresLevelAboveOneAndOnlyConsumesAnUnresolvedCurse()
        {
            var fixture = new CharacterTestDeck(
                Identity("orc", CardCategory.Race, "race_orc"),
                Identity("curse", CardCategory.Curse, "curse"));
            var turn = fixture.Turn;
            var state = fixture.State;
            fixture.Identity.TryPlay(state, fixture.Card("orc").Id, in turn);
            var curse = fixture.Card("curse");
            Assert.That(fixture.Deck.TryMove(curse.Id, CardZone.Resolving, state.Id), Is.True);
            Assert.That(fixture.Identity.TryCancelCurseAsOrc(state, curse.Id), Is.False);
            state.SetResolvedLevel(3);
            Assert.That(fixture.Identity.TryCancelCurseAsOrc(state, curse.Id), Is.True);
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(state.Level, Is.EqualTo(2));
            Assert.That(fixture.Identity.TryCancelCurseAsOrc(state, curse.Id), Is.False);
        }

        private static CardDefinition Identity(string id, CardCategory category, string handler, int copies = 1) =>
            new CardDefinition(id, "base_game", CardDeckType.Door, category, copies, specialHandlerId: handler);
    }

    internal sealed class CharacterTestDeck
    {
        public CharacterTestDeck(params CardDefinition[] cards)
        {
            Events = new DomainEventBus();
            Deck = new CardDeckEngine(3, cards, Events);
            State = new CharacterState(new PlayerId(1), "female", Deck);
            Equipment = new CharacterEquipmentService(Deck);
            Identity = new CharacterIdentityService(Deck, Equipment);
            Deck.Draw(CardDeckType.Door, State.Id, Deck.DeckCount(CardDeckType.Door));
            Deck.Draw(CardDeckType.Treasure, State.Id, Deck.DeckCount(CardDeckType.Treasure));
        }

        public DomainEventBus Events { get; }
        public CardDeckEngine Deck { get; }
        public CharacterState State { get; }
        public CharacterEquipmentService Equipment { get; }
        public CharacterIdentityService Identity { get; }
        public CharacterActionContext Turn => new CharacterActionContext(State.Id, TurnPhase.StartOfTurnPrep);

        public CardInstance Card(string id) => Deck.Cards.First(card => card.Definition.CardId == id);

        public static CardDefinition Item(string id, CardSlot slot, string handler = null, int handDelta = 0,
            CardOverlaySlot overlay = CardOverlaySlot.None, bool isBig = false, bool countsTowardBig = true,
            string[] allowedRaces = null, string[] forbiddenRaces = null, string requiredGender = null) =>
            new CardDefinition(id, "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                specialHandlerId: handler, slot: slot, overlaySlot: overlay, handSlotDelta: handDelta,
                isBig: isBig, countsTowardBigLimit: countsTowardBig,
                restrictions: new CardRestrictions(allowedRaces: allowedRaces, forbiddenRaces: forbiddenRaces,
                    requiredGender: requiredGender));
    }
}
