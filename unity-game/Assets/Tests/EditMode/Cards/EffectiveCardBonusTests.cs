using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Cards
{
    public sealed class EffectiveCardBonusTests
    {
        private static readonly PlayerId First = new PlayerId(1);
        private static readonly PlayerId Second = new PlayerId(2);

        [TestCase(BonusCombineMode.Sum, 6)]
        [TestCase(BonusCombineMode.Max, 4)]
        public void Bonus_CombinesOnlyMatchingBonuses(BonusCombineMode mode, int expected)
        {
            var item = Equipment("helmet", new CardBonus(1, mode,
                new[] { new CardConditionalBonus("race", "elf", 2), new CardConditionalBonus("race", "dwarf", 3) }));
            Assert.That(CardBonusCalculator.Calculate(item, Identity("human")), Is.EqualTo(1));
            Assert.That(CardBonusCalculator.Calculate(item, Identity("elf")), Is.EqualTo(3));
            Assert.That(CardBonusCalculator.Calculate(item, Identity("elf", "dwarf")), Is.EqualTo(expected));
            Assert.That(CardBonusCalculator.Calculate(item, Identity("Elf")), Is.EqualTo(1));
        }

        [Test]
        public void Bonus_UsesNegativeMaxWhenEveryMatchIsNegativeAndDoesNotCapTheResult()
        {
            var item = Equipment("gear", new CardBonus(20, BonusCombineMode.Max,
                new[] { new CardConditionalBonus("race", "elf", -5), new CardConditionalBonus("race", "dwarf", -2) }));
            Assert.That(CardBonusCalculator.Calculate(item, Identity("elf", "dwarf"), attachedEnhancerBonus: 14),
                Is.EqualTo(32));
        }

        [Test]
        public void BeardAndIgnoreRestrictions_NeverReplaceThePlayersActualRace()
        {
            var bonus = new CardBonus(4, conditionalBonuses: new[]
            {
                new CardConditionalBonus("race", "dwarf", 3), new CardConditionalBonus("race", "elf", 2)
            });
            var restrictions = new CardRestrictions(allowedRaces: new[] { "dwarf" });
            var weapon = Equipment("weapon", bonus, restrictions, CardSlot.Hand1);
            var hat = Equipment("hat", bonus, restrictions, CardSlot.Head);
            var beardedElf = new CardBonusIdentity(new OrdinalStringSet(new[] { "elf" }), null, "male", hasFakeBeard: true);
            Assert.That(CardBonusCalculator.Calculate(weapon, Identity("elf")), Is.Zero);
            Assert.That(CardBonusCalculator.Calculate(weapon, beardedElf), Is.EqualTo(6));
            Assert.That(CardBonusCalculator.Calculate(hat, beardedElf), Is.Zero);
            Assert.That(CardBonusCalculator.Calculate(hat, beardedElf, ignoreRestrictions: true), Is.EqualTo(6));
            Assert.That(CardBonusCalculator.Calculate(weapon, beardedElf, hasCursedThingy: true, attachedEnhancerBonus: 2), Is.Zero);
        }

        [TestCase(CardZone.InDiscard, CardZoneChangeReason.Sold)]
        [TestCase(CardZone.InDiscard, CardZoneChangeReason.Curse)]
        [TestCase(CardZone.ExiledFromMatch, CardZoneChangeReason.Exiled)]
        public void Enhancer_IsDiscardedWithItsEquipment(CardZone hostDestination, CardZoneChangeReason reason)
        {
            var fixture = new CardRulesTestDeck(Equipment("host", new CardBonus(3)), Enhancer(),
                Equipment("other", new CardBonus(1)));
            CardInstance host = Equip(fixture, "host");
            CardInstance enhancer = fixture.Give("enhancer", First);
            CardInstance other = Equip(fixture, "other");
            using var tracker = new ItemEnhancerTracker(fixture.Deck, fixture.Events);
            Assert.That(tracker.TryAttach(First, enhancer.Id, host.Id, Identity("human")), Is.True);
            Assert.That(tracker.TryAttach(First, enhancer.Id, other.Id, Identity("human")), Is.False);
            Assert.That(tracker.GetAttachedBonus(host.Id), Is.EqualTo(2));
            Assert.That(fixture.Deck.TryMove(host.Id, hostDestination, null, reason), Is.True);
            Assert.That(enhancer.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(tracker.GetAttachedBonus(host.Id), Is.Zero);
            Assert.That(other.Zone, Is.EqualTo(CardZone.Equipped));
        }

        [TestCase(CardZoneChangeReason.Stolen)]
        [TestCase(CardZoneChangeReason.TradeDelivery)]
        [TestCase(CardZoneChangeReason.DeathLooting)]
        public void Enhancer_StaysAttachedWhenEquipmentTransfers(CardZoneChangeReason reason)
        {
            var fixture = new CardRulesTestDeck(Equipment("host", new CardBonus(3)), Enhancer());
            CardInstance host = Equip(fixture, "host");
            CardInstance enhancer = fixture.Give("enhancer", First);
            using var tracker = new ItemEnhancerTracker(fixture.Deck, fixture.Events);
            Assert.That(tracker.TryAttach(First, enhancer.Id, host.Id, Identity("human")), Is.True);
            Assert.That(fixture.Deck.TryMove(host.Id, CardZone.InHand, Second, reason), Is.True);
            Assert.That(enhancer.OwnerId, Is.EqualTo(Second));
            Assert.That(tracker.GetAttachedBonus(host.Id), Is.EqualTo(2));
        }

        [Test]
        public void Enhancer_RequiresPositivePermanentHost()
        {
            var fixture = new CardRulesTestDeck(Equipment("zero", new CardBonus(0)), Enhancer());
            CardInstance host = Equip(fixture, "zero");
            CardInstance enhancer = fixture.Give("enhancer", First);
            using var tracker = new ItemEnhancerTracker(fixture.Deck, fixture.Events);
            Assert.That(tracker.TryAttach(First, enhancer.Id, host.Id, Identity("human")), Is.False);
            Assert.That(tracker.TryAttach(First, enhancer.Id, enhancer.Id, Identity("human")), Is.False);
            Assert.That(enhancer.Zone, Is.EqualTo(CardZone.InHand));
        }

        [TestCase(CurseOrigin.PlayerPlayed, true, false)]
        [TestCase(CurseOrigin.KickOpenDoor, false, true)]
        [TestCase(CurseOrigin.CardEffect, false, false)]
        public void CurseOrigin_OnlyMatchingProtectionBlocks(CurseOrigin origin, bool hatBlocks, bool footwearBlocks)
        {
            var hat = new CardDefinition("hat", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                specialHandlerId: "block_player_played_curses");
            var footwear = new CardDefinition("footwear", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                specialHandlerId: "block_kick_open_door_curses");
            Assert.That(CurseOriginFilter.IsBlocked(origin, new[] { hat }), Is.EqualTo(hatBlocks));
            Assert.That(CurseOriginFilter.IsBlocked(origin, new[] { footwear }), Is.EqualTo(footwearBlocks));
        }

        private static CardInstance Equip(CardRulesTestDeck fixture, string id)
        {
            CardInstance card = fixture.Give(id, First);
            Assert.That(fixture.Deck.TryMove(card.Id, CardZone.Equipped, First), Is.True);
            return card;
        }

        private static CardBonusIdentity Identity(params string[] races) =>
            new CardBonusIdentity(new OrdinalStringSet(races), null, "male");

        private static CardDefinition Equipment(string id, CardBonus bonus, CardRestrictions restrictions = null,
            CardSlot slot = CardSlot.None) =>
            new CardDefinition(id, "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                bonus: bonus, restrictions: restrictions, slot: slot);

        private static CardDefinition Enhancer() => new CardDefinition("enhancer", "unnatural_axe",
            CardDeckType.Treasure, CardCategory.ItemEnhancer, enhancerData: new CardEnhancerData(itemBonusDelta: 2));
    }
}
