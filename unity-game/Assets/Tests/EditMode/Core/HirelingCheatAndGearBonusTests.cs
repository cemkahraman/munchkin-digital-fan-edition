using System;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class HirelingCheatAndGearBonusTests
    {
        private static readonly PlayerId Owner = new PlayerId(1);
        private static readonly PlayerId Other = new PlayerId(2);

        [Test]
        public void Hireling_IsSingleOwnerTurnOnlyAndLocksTheCarriedItem()
        {
            using var match = new Fixture();
            var hireling = match.Card("hireling");
            var duplicate = match.Card("hireling_two");
            var armour = match.Card("armour");
            var helmet = match.Card("helmet");

            Assert.That(match.Hirelings.TryPlay(Owner, hireling.Id, false, false), Is.False);
            Assert.That(match.Hirelings.TryPlay(Owner, hireling.Id, true, true), Is.False);
            Assert.That(match.Hirelings.TryPlay(Owner, hireling.Id, true, false, false), Is.False);
            Assert.That(match.Hirelings.TryPlay(Owner, hireling.Id, true, false), Is.True);
            Assert.That(match.Hirelings.GetState(Owner), Is.EqualTo(HirelingState.ActiveEmpty));
            Assert.That(match.Hirelings.TryPlay(Owner, duplicate.Id, true, false), Is.False);
            Assert.That(match.Hirelings.TryCarry(Owner, armour.Id, true, true), Is.False);
            Assert.That(match.Hirelings.TryCarry(Owner, armour.Id, true, false), Is.True);
            Assert.That(match.Hirelings.TryCarry(Owner, helmet.Id, true, false), Is.False);
            Assert.That(match.Hirelings.TryRelease(Owner, true, true), Is.False);
            Assert.That(match.Hirelings.GetState(Owner), Is.EqualTo(HirelingState.ActiveCarryingLocked));
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(4));
        }

        [Test]
        public void HirelingWhenSacrificed_DiscardOccursAtomicallyAndOnlyForEscape()
        {
            using var match = new Fixture();
            match.SetUpHireling("armour");
            int discards = 0;
            using var watch = match.Events.Subscribe<CardOwnershipOrZoneChangedEvent>(
                (in CardOwnershipOrZoneChangedEvent move) =>
                {
                    if (move.NewZone != CardZone.InDiscard)
                        return;
                    Assert.That(match.Card("hireling").Zone, Is.EqualTo(CardZone.InDiscard));
                    Assert.That(match.Card("armour").Zone, Is.EqualTo(CardZone.InDiscard));
                    discards++;
                });

            Assert.That(match.Hirelings.TrySacrifice(Owner, false), Is.False);
            Assert.That(match.Hirelings.TrySacrifice(Owner, true), Is.True);
            Assert.That(discards, Is.EqualTo(2));
            Assert.That(match.Hirelings.GetState(Owner), Is.EqualTo(HirelingState.None));
        }

        [TestCase("release", CardZone.InBackpack, CardZone.InDiscard, HirelingState.None)]
        [TestCase("steal", CardZone.InHand, CardZone.InDiscard, HirelingState.None)]
        [TestCase("curse item", CardZone.InDiscard, CardZone.Equipped, HirelingState.ActiveEmpty)]
        [TestCase("curse hireling", CardZone.InDiscard, CardZone.InDiscard, HirelingState.None)]
        [TestCase("kill", CardZone.InDiscard, CardZone.InDiscard, HirelingState.None)]
        public void HirelingLoss_UsesDifferentOutcomesForItemAndHireling(string action, CardZone itemZone,
            CardZone hirelingZone, HirelingState expectedState)
        {
            using var match = new Fixture();
            match.SetUpHireling("armour");
            var armour = match.Card("armour");
            var hireling = match.Card("hireling");
            bool applied = action switch
            {
                "release" => match.Hirelings.TryRelease(Owner, true, false),
                "steal" => match.Deck.TryMove(armour.Id, CardZone.InHand, Other, CardZoneChangeReason.Stolen),
                "curse item" => match.Deck.TryMove(armour.Id, CardZone.InDiscard, null, CardZoneChangeReason.Curse),
                "curse hireling" => match.Deck.TryMove(hireling.Id, CardZone.InDiscard, null, CardZoneChangeReason.Curse),
                "kill" => match.Hirelings.TryKill(Owner),
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
            Assert.That(applied, Is.True);
            Assert.That(armour.Zone, Is.EqualTo(itemZone));
            Assert.That(hireling.Zone, Is.EqualTo(hirelingZone));
            Assert.That(match.Hirelings.GetState(Owner), Is.EqualTo(expectedState));
            if (action == "steal")
                Assert.That(armour.OwnerId, Is.EqualTo(Other));
        }

        [Test]
        public void CheatAndHireling_ExcludeEachOtherAndKeepConditionsBoundToPlayerIdentity()
        {
            using var match = new Fixture();
            match.SetUpHireling("helmet");
            var cheat = match.Card("cheat");
            var sword = match.Card("restricted_sword");
            Assert.That(match.Cheats.TryAttach(Owner, cheat.Id, match.Card("helmet").Id, true, false), Is.False);
            Assert.That(match.Cheats.TryAttach(Owner, cheat.Id, sword.Id, true, true), Is.False);
            Assert.That(match.Cheats.TryAttach(Owner, cheat.Id, sword.Id, true, false), Is.True);
            Assert.That(match.Cheats.IsCheated(sword.Id), Is.True);
            Assert.That(match.Hirelings.TryRelease(Owner, true, false), Is.True);
            Assert.That(match.Hirelings.TryPlay(Owner, match.Card("hireling_two").Id, true, false), Is.True);
            Assert.That(match.Hirelings.TryCarry(Owner, sword.Id, true, false), Is.False);

            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(3));
            Assert.That(match.Hirelings.TryCarry(Owner, match.Card("helmet").Id, true, false), Is.True);
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(4));
        }

        [Test]
        public void CheatedItem_DoesNotConsumeHandsOrBigItemCapacity()
        {
            using var match = new Fixture();
            Assert.That(match.Cheats.TryAttach(Owner, match.Card("cheat").Id,
                match.Card("restricted_sword").Id, true, false), Is.True);
            Assert.That(match.Equipment.TryEquip(match.Character, match.Card("axe").Id, match.Action), Is.True);
            Assert.That(match.Equipment.TryEquip(match.Character, match.Card("armour").Id, match.Action), Is.False);
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(7));
        }

        [TestCase(CardZoneChangeReason.Stolen, CardZone.InHand, true)]
        [TestCase(CardZoneChangeReason.TradeDelivery, CardZone.InBackpack, true)]
        [TestCase(CardZoneChangeReason.Curse, CardZone.InDiscard, false)]
        [TestCase(CardZoneChangeReason.Sold, CardZone.InDiscard, false)]
        [TestCase(CardZoneChangeReason.VoluntaryDiscard, CardZone.InBackpack, false)]
        public void CheatedItemLeavingActiveEquipment_DiscardsItsCheat(
            CardZoneChangeReason reason, CardZone zone, bool newOwner)
        {
            using var match = new Fixture();
            var cheat = match.Card("cheat");
            var armour = match.Card("armour");
            Assert.That(match.Cheats.TryAttach(Owner, cheat.Id, armour.Id, true, false), Is.True);

            PlayerId? recipient = zone == CardZone.InDiscard ? (PlayerId?)null : newOwner ? Other : Owner;
            Assert.That(match.Deck.TryMove(armour.Id, zone, recipient, reason), Is.True);
            Assert.That(armour.Zone, Is.EqualTo(zone));
            Assert.That(armour.OwnerId, Is.EqualTo(recipient));
            Assert.That(cheat.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(match.Cheats.IsCheated(armour.Id), Is.False);
        }

        [Test]
        public void DeathLoot_LeavesHirelingAndItemInThePoolButDiscardsCheat()
        {
            using var match = new Fixture();
            match.SetUpHireling("armour");
            var cheat = match.Card("cheat");
            var sword = match.Card("restricted_sword");
            Assert.That(match.Cheats.TryAttach(Owner, cheat.Id, sword.Id, true, false), Is.True);

            match.Hirelings.ReleaseForDeath(Owner);
            match.Cheats.ReleaseForDeath(Owner);

            Assert.That(match.Card("hireling").Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(match.Card("armour").Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(sword.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(cheat.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(match.Deck.TryMove(match.Card("armour").Id, CardZone.InHand, Other,
                CardZoneChangeReason.DeathLooting), Is.True);
            Assert.That(match.Card("hireling").Zone, Is.EqualTo(CardZone.Equipped));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GearAndGenderCurse_UseActiveEquipmentAndApplyThePenaltyAtTheRightCombat(bool inCombat)
        {
            using var match = new Fixture();
            Assert.That(match.Identity.TryPlay(match.Character, match.Card("elf").Id, match.Action), Is.True);
            match.Equip("helmet");
            match.Equip("sword");
            match.SetUpHireling("armour");

            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(11));
            Assert.That(match.Deck.TryMove(match.Card("axe").Id, CardZone.InBackpack, Owner), Is.True);
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(11));
            Assert.That(match.Deck.TryMove(match.Card("axe").Id, CardZone.InDiscard, null), Is.True);
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(11));
            match.Identity.ApplyGenderCurse(match.Character, inCombat);

            Assert.That(match.Card("sword").Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(7));
            Assert.That(match.Character.ActiveCombatPenalty, Is.EqualTo(inCombat ? -5 : 0));
            Assert.That(match.Character.PendingCombatPenalty, Is.EqualTo(inCombat ? 0 : -5));
            if (!inCombat)
                match.Character.EnterCombat();
            Assert.That(match.Character.ActiveCombatPenalty, Is.EqualTo(-5));
            match.Character.CleanupCombat();
            Assert.That(match.Character.ActiveCombatPenalty, Is.Zero);
            Assert.That(match.Character.PendingCombatPenalty, Is.Zero);
        }

        [Test]
        public void GearBonus_UsesAttachedEnhancersAndDoesNotClampOrCountOtherOwners()
        {
            using var match = new Fixture();
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.Zero);
            match.Equip("huge");
            var huge = match.Card("huge");
            Assert.That(match.Enhancers.TryAttach(Owner, match.Card("enhancer").Id, huge.Id,
                match.Character.BonusIdentity), Is.True);
            Assert.That(match.Deck.TryMove(match.Card("sword").Id, CardZone.InHand, Other), Is.True);
            Assert.That(match.Deck.TryMove(match.Card("sword").Id, CardZone.Equipped, Other), Is.True);
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.EqualTo(52));
            match.CursedItem = huge.Id;
            Assert.That(match.Bonus.Calculate(Owner, match.Character.BonusIdentity), Is.Zero);
        }

        private sealed class Fixture : IDisposable
        {
            public Fixture()
            {
                Deck = new CardDeckEngine(123UL, new[]
                {
                    Special("hireling", "hireling", 1), Special("hireling_two", "hireling", 1),
                    Special("cheat", "cheat_attach_to_item", 0),
                    Gear("armour", 3, CardSlot.Armor, isBig: true),
                    Gear("helmet", 1, CardSlot.Head, condition: new CardConditionalBonus("race", "elf", 2)),
                    Gear("sword", 4, CardSlot.Hand1, new CardRestrictions(requiredGender: "female")),
                    Gear("axe", 5, CardSlot.Hand2, isBig: true),
                    Gear("restricted_sword", 2, CardSlot.Hand2, new CardRestrictions(allowedRaces: new[] { "elf" }),
                        new CardConditionalBonus("race", "elf", 3), isBig: true),
                    Gear("huge", 50, CardSlot.Hand2),
                    new CardDefinition("elf", "base_game", CardDeckType.Treasure, CardCategory.Race,
                        specialHandlerId: "race_elf"),
                    new CardDefinition("enhancer", "base_game", CardDeckType.Treasure, CardCategory.ItemEnhancer,
                        enhancerData: new CardEnhancerData(itemBonusDelta: 2))
                }, Events);
                Deck.Draw(CardDeckType.Treasure, Owner, Deck.Cards.Count);
                Hirelings = new HirelingController(Deck, Events);
                Cheats = new CheatAttachmentService(Deck, Events, Hirelings);
                Enhancers = new ItemEnhancerTracker(Deck, Events);
                Bonus = new TotalGearBonusCalculator(Deck, Hirelings, Cheats, Enhancers, id => CursedItem == id);
                Equipment = new CharacterEquipmentService(Deck, id => Hirelings.IsCarried(id) || Cheats.IsCheated(id));
                Identity = new CharacterIdentityService(Deck, Equipment);
            }

            public DomainEventBus Events { get; } = new DomainEventBus();
            public CardDeckEngine Deck { get; }
            public CharacterState Character { get; } = new CharacterState(Owner, "female");
            public CharacterActionContext Action { get; } = new CharacterActionContext(Owner, TurnPhase.StartOfTurnPrep);
            public HirelingController Hirelings { get; }
            public CheatAttachmentService Cheats { get; }
            public ItemEnhancerTracker Enhancers { get; }
            public TotalGearBonusCalculator Bonus { get; }
            public CharacterEquipmentService Equipment { get; }
            public CharacterIdentityService Identity { get; }
            public CardInstanceId? CursedItem { get; set; }

            public CardInstance Card(string id) => Deck.Cards.Single(card => card.Definition.CardId == id);

            public void Equip(string id) => Assert.That(Deck.TryMove(Card(id).Id, CardZone.Equipped, Owner), Is.True);

            public void SetUpHireling(string itemId)
            {
                Assert.That(Hirelings.TryPlay(Owner, Card("hireling").Id, true, false), Is.True);
                Assert.That(Hirelings.TryCarry(Owner, Card(itemId).Id, true, false), Is.True);
            }

            public void Dispose()
            {
                Enhancers.Dispose();
                Cheats.Dispose();
                Hirelings.Dispose();
            }

            private static CardDefinition Special(string id, string handler, int bonus) =>
                new CardDefinition(id, "base_game", CardDeckType.Treasure, CardCategory.Special,
                    specialHandlerId: handler, bonus: new CardBonus(bonus));

            private static CardDefinition Gear(string id, int bonus, CardSlot slot, CardRestrictions restrictions = null,
                CardConditionalBonus? condition = null, bool isBig = false) =>
                new CardDefinition(id, "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    bonus: new CardBonus(bonus, conditionalBonuses: condition.HasValue ? new[] { condition.Value } : null),
                    restrictions: restrictions, slot: slot, isBig: isBig);
        }
    }
}
