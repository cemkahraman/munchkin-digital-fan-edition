using System;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class CursedThingyBoomerangAndDeathTests
    {
        private static readonly PlayerId Owner = new PlayerId(1);
        private static readonly PlayerId Other = new PlayerId(2);

        [TestCase(CardZone.InHand, CardZoneChangeReason.SelfZoneMove)]
        [TestCase(CardZone.InBackpack, CardZoneChangeReason.SelfZoneMove)]
        [TestCase(CardZone.InDiscard, CardZoneChangeReason.SelfZoneMove)]
        [TestCase(CardZone.InDiscard, CardZoneChangeReason.Sold)]
        [TestCase(CardZone.InHand, CardZoneChangeReason.TradeDelivery)]
        [TestCase(CardZone.InHand, CardZoneChangeReason.Charity)]
        public void CursedItemBlocksVoluntaryMoves(CardZone zone, CardZoneChangeReason reason)
        {
            using var f = new Fixture();
            Assert.That(f.Curses.TryApply(f.Sword.Id), Is.True);
            PlayerId? target = zone == CardZone.InDiscard ? (PlayerId?)null : Other;
            Assert.That(f.Deck.TryMove(f.Sword.Id, zone, target, reason), Is.False);
            Assert.That(f.Sword.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(f.Sword.OwnerId, Is.EqualTo(Owner));
        }

        [Test]
        public void CursedSwapIsAtomicAndCleanseAllowsReplacement()
        {
            using var f = new Fixture();
            var equipment = new CharacterEquipmentService(f.Deck, lockedItem: f.Curses.HasCurse);
            var state = new CharacterState(Owner, "male");
            var context = new CharacterActionContext(Owner, TurnPhase.StartOfTurnPrep);
            Assert.That(f.Curses.TryApply(f.Sword.Id), Is.True);
            Assert.That(equipment.TrySwapEquippedItem(state, f.Sword.Id, f.Boomerang.Id, context), Is.False);
            Assert.That(f.Boomerang.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(f.Sword.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(f.Curses.TryCleanse(f.Sword.Id), Is.True);
            Assert.That(equipment.TrySwapEquippedItem(state, f.Sword.Id, f.Boomerang.Id, context), Is.True);
        }

        [TestCase(CardZoneChangeReason.Stolen, CardZone.InHand)]
        [TestCase(CardZoneChangeReason.DeathLooting, CardZone.InHand)]
        [TestCase(CardZoneChangeReason.Curse, CardZone.InDiscard)]
        [TestCase(CardZoneChangeReason.BadStuff, CardZone.InDiscard)]
        public void ForcedLossCleansesItem(CardZoneChangeReason reason, CardZone zone)
        {
            using var f = new Fixture();
            Assert.That(f.Curses.TryApply(f.Sword.Id), Is.True);
            Assert.That(f.Deck.TryMove(f.Sword.Id, zone, zone == CardZone.InHand ? Other : (PlayerId?)null, reason), Is.True);
            Assert.That(f.Curses.HasCurse(f.Sword.Id), Is.False);
            if (zone == CardZone.InHand)
                Assert.That(f.Deck.TryMove(f.Sword.Id, CardZone.InHand, Owner, CardZoneChangeReason.TradeDelivery), Is.True);
        }

        [Test]
        public void DeathCleansesAndCancelsPendingReturn()
        {
            using var f = new Fixture();
            f.Curses.TryApply(f.Sword.Id);
            f.Deck.TryMove(f.Boomerang.Id, CardZone.InHand, Other, CardZoneChangeReason.Stolen);
            Assert.That(f.Returns.Capture().Count, Is.EqualTo(1));
            f.Events.Publish(new PlayerDiedEvent(Owner, false));
            Assert.That(f.Curses.HasCurse(f.Sword.Id), Is.False);
            Assert.That(f.Returns.Capture(), Is.Empty);
        }

        [TestCase(CardZoneChangeReason.Stolen, CardZone.InHand, true)]
        [TestCase(CardZoneChangeReason.Curse, CardZone.InDiscard, true)]
        [TestCase(CardZoneChangeReason.Sold, CardZone.InDiscard, true)]
        [TestCase(CardZoneChangeReason.TradeDelivery, CardZone.InHand, false)]
        [TestCase(CardZoneChangeReason.Charity, CardZone.InHand, false)]
        [TestCase(CardZoneChangeReason.DeathLooting, CardZone.InHand, false)]
        [TestCase(CardZoneChangeReason.NoCorpseLootingDeath, CardZone.InDiscard, false)]
        [TestCase(CardZoneChangeReason.BadStuff, CardZone.InDiscard, false)]
        public void BoomerangReturnsOnlyForEligibleLossCauses(CardZoneChangeReason reason, CardZone zone, bool returns)
        {
            using var f = new Fixture();
            Assert.That(f.Deck.TryMove(f.Boomerang.Id, zone, zone == CardZone.InHand ? Other : (PlayerId?)null, reason), Is.True);
            Assert.That(f.Returns.Capture().Count, Is.EqualTo(returns ? 1 : 0));
            f.BeginTurn(Other, 2);
            Assert.That(f.Boomerang.OwnerId == Owner, Is.False);
            f.BeginTurn(Owner, 3);
            Assert.That(f.Boomerang.OwnerId == Owner, Is.EqualTo(returns));
            Assert.That(f.Returns.Capture(), Is.Empty);
        }

        [Test]
        public void PendingDiscardIsProtectedFromReshuffleAndLaterTradeCancelsReturn()
        {
            using var f = new Fixture();
            f.Deck.TryMove(f.Boomerang.Id, CardZone.InDiscard, null, CardZoneChangeReason.Sold);
            Assert.That(f.Deck.Draw(CardDeckType.Treasure, Other, 1), Is.Empty);
            Assert.That(f.Boomerang.Zone, Is.EqualTo(CardZone.InDiscard));
            f.Deck.TryMove(f.Boomerang.Id, CardZone.InHand, Other, CardZoneChangeReason.TradeDelivery);
            Assert.That(f.Returns.Capture(), Is.Empty);
            f.BeginTurn(Owner, 2);
            Assert.That(f.Boomerang.OwnerId, Is.EqualTo(Other));
        }

        [Test]
        public void SnapshotRestoresCurseAndPendingReturnTogetherAndRejectsCorruption()
        {
            using var f = new Fixture();
            f.Curses.TryApply(f.Sword.Id);
            f.Deck.TryMove(f.Boomerang.Id, CardZone.InHand, Other, CardZoneChangeReason.Stolen);
            string snapshot = f.Adapter.Capture();
            f.Curses.TryCleanse(f.Sword.Id);
            f.Returns.CancelForDeath(Owner);
            f.Adapter.Restore(snapshot);
            Assert.That(f.Curses.HasCurse(f.Sword.Id), Is.True);
            Assert.That(f.Returns.Capture().Count, Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => f.Adapter.Restore(Convert.ToBase64String(new byte[12])));
            Assert.That(f.Curses.HasCurse(f.Sword.Id), Is.True);
            f.BeginTurn(Owner, 2);
            Assert.That(f.Boomerang.OwnerId, Is.EqualTo(Owner));
        }

        [Test]
        public void EnhancedCursedItemHasZeroBonusAndTheftTransfersEnhancement()
        {
            using var f = new Fixture();
            using var hirelings = new HirelingController(f.Deck, f.Events);
            using var cheats = new CheatAttachmentService(f.Deck, f.Events, hirelings);
            using var enhancers = new ItemEnhancerTracker(f.Deck, f.Events);
            var bonus = new TotalGearBonusCalculator(f.Deck, hirelings, cheats, enhancers, f.Curses.HasCurse);
            var identity = new CharacterState(Owner, "male").BonusIdentity;
            Assert.That(enhancers.TryAttach(Owner, f.Enhancer.Id, f.Sword.Id, identity, false, false), Is.True);
            Assert.That(bonus.Calculate(Owner, identity), Is.EqualTo(6));
            f.Curses.TryApply(f.Sword.Id);
            Assert.That(bonus.Calculate(Owner, identity), Is.Zero);
            Assert.That(f.Deck.TryMove(f.Sword.Id, CardZone.InHand, Other, CardZoneChangeReason.Stolen), Is.True);
            Assert.That(f.Enhancer.OwnerId, Is.EqualTo(Other));
            Assert.That(f.Curses.HasCurse(f.Sword.Id), Is.False);
            f.Deck.TryMove(f.Sword.Id, CardZone.Equipped, Other);
            Assert.That(bonus.Calculate(Other, new CharacterState(Other, "male").BonusIdentity), Is.EqualTo(6));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DwarfLossKeepsCursedBigItemsAndFoldsEveryUncursedBigItem(int cursedCount)
        {
            var events = new DomainEventBus();
            var definitions = new[]
            {
                new CardDefinition("dwarf", "base_game", CardDeckType.Treasure, CardCategory.Race,
                    specialHandlerId: "race_dwarf"),
                new CardDefinition("big_head", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    slot: CardSlot.Head, isBig: true),
                new CardDefinition("big_armor", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    slot: CardSlot.Armor, isBig: true),
                new CardDefinition("big_feet", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    slot: CardSlot.Footwear, isBig: true),
                new CardDefinition("replacement", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    slot: CardSlot.Hand0, isBig: true),
                new CardDefinition("ordinary", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    slot: CardSlot.Hand1)
            };
            var deck = new CardDeckEngine(42, definitions, events);
            deck.Draw(CardDeckType.Treasure, Owner, definitions.Length);
            using var curses = new CursedThingyService(deck, events);
            var equipment = new CharacterEquipmentService(deck, lockedItem: curses.HasCurse);
            var identity = new CharacterIdentityService(deck, equipment);
            var state = new CharacterState(Owner, "male");
            var context = new CharacterActionContext(Owner, TurnPhase.StartOfTurnPrep);
            var dwarf = deck.Cards.Single(card => card.Definition.CardId == "dwarf");
            var big = deck.Cards.Where(card => card.Definition.CardId.StartsWith("big_", StringComparison.Ordinal))
                .OrderBy(card => card.Id.Value).ToArray();
            Assert.That(identity.TryPlay(state, dwarf.Id, context), Is.True);
            foreach (CardInstance card in big)
                Assert.That(equipment.TryEquip(state, card.Id, context), Is.True);
            foreach (CardInstance card in big.Take(cursedCount))
                Assert.That(curses.TryApply(card.Id), Is.True);

            var combat = new CharacterActionContext(Owner, TurnPhase.CombatSubflow, inCombat: true);
            Assert.That(identity.TryRemove(state, dwarf.Id, combat, forced: true), Is.True);
            Assert.That(state.IsDwarf, Is.False);
            foreach (CardInstance card in big.Take(cursedCount))
            {
                Assert.That(card.Zone, Is.EqualTo(CardZone.Equipped));
                Assert.That(curses.HasCurse(card.Id), Is.True);
            }
            foreach (CardInstance card in big.Skip(cursedCount))
            {
                Assert.That(card.Zone, Is.EqualTo(CardZone.InBackpack));
                Assert.That(card.OwnerId, Is.EqualTo(Owner));
            }
            Assert.That(equipment.NeedsBigItemChoice(state), Is.False);
            var replacement = deck.Cards.Single(card => card.Definition.CardId == "replacement");
            Assert.That(equipment.TryEquip(state, replacement.Id, context), Is.False);
            Assert.That(equipment.TryRemoveEquipped(state, big[0].Id, context), Is.False);
            var ordinary = deck.Cards.Single(card => card.Definition.CardId == "ordinary");
            Assert.That(equipment.TryEquip(state, ordinary.Id, context), Is.True);
        }

        private sealed class Fixture : IDisposable
        {
            public DomainEventBus Events { get; } = new DomainEventBus();
            public CardDeckEngine Deck { get; }
            public CursedThingyService Curses { get; }
            public BoomerangReturnTracker Returns { get; }
            public CharacterDeathLootingAdapter Adapter { get; }
            public CardInstance Sword => Deck.Cards.Single(card => card.Definition.CardId == "sword");
            public CardInstance Boomerang => Deck.Cards.Single(card => card.Definition.CardId == "boomerang");
            public CardInstance Enhancer => Deck.Cards.Single(card => card.Definition.CardId == "enhancer");
            private readonly TurnView _turn = new TurnView();

            public Fixture()
            {
                Deck = new CardDeckEngine(123, new[]
                {
                    new CardDefinition("sword", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                        bonus: new CardBonus(4), slot: CardSlot.Hand1),
                    new CardDefinition("boomerang", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                        specialHandlerId: "boomdagger_cause_aware_return", slot: CardSlot.Hand0),
                    new CardDefinition("enhancer", "base_game", CardDeckType.Treasure, CardCategory.ItemEnhancer,
                        enhancerData: new CardEnhancerData(itemBonusDelta: 2))
                }, Events);
                Deck.Draw(CardDeckType.Treasure, Owner, 3);
                Deck.TryMove(Sword.Id, CardZone.Equipped, Owner);
                Curses = new CursedThingyService(Deck, Events);
                Returns = new BoomerangReturnTracker(Deck, Events, _turn);
                Adapter = new CharacterDeathLootingAdapter(Curses, Returns, Deck, Events,
                    seat => seat == Owner || seat == Other);
            }

            public void BeginTurn(PlayerId owner, int number)
            {
                _turn.ActivePlayer = owner;
                _turn.TurnNumber = number;
                Events.Publish(new TurnPhaseChangedEvent(TurnPhase.TurnEndAutosave, TurnPhase.StartOfTurnPrep, owner, number));
            }

            public void Dispose()
            {
                Adapter.Dispose();
                Returns.Dispose();
                Curses.Dispose();
            }
        }

        private sealed class TurnView : ITurnStateMachine
        {
            public TurnPhase Phase => TurnPhase.StartOfTurnPrep;
            public PlayerId ActivePlayer { get; set; } = Owner;
            public int ActiveSeatIndex => 0;
            public int TurnNumber { get; set; } = 1;
        }
    }
}
