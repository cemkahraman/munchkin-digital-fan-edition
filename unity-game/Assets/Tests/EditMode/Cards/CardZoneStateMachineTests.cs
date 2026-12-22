using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Cards
{
    public sealed class CardZoneStateMachineTests
    {
        [Test]
        public void BackpackPickup_RequiresActiveLivingOwnerOutOfCombatWithSpaceInHand()
        {
            var owner = new PlayerId(1);
            var bus = new DomainEventBus();
            var deck = new CardDeckEngine(42, new[]
            {
                new CardDefinition("equipment", "base_game", CardDeckType.Treasure, CardCategory.Equipment, 6),
                new CardDefinition("one_shot", "base_game", CardDeckType.Treasure, CardCategory.OneShot)
            }, bus);
            var dealt = deck.Draw(CardDeckType.Treasure, owner, 6);
            CardInstance item = dealt.First(card => card.Definition.Category == CardCategory.Equipment);
            Assert.That(deck.TryMove(item.Id, CardZone.Equipped, owner), Is.True);
            CardOwnershipOrZoneChangedEvent change = default;
            using var sub = bus.Subscribe((in CardOwnershipOrZoneChangedEvent current) => change = current);
            Assert.That(deck.TryMove(item.Id, CardZone.InBackpack, owner), Is.True);
            Assert.That(change.PreviousZone, Is.EqualTo(CardZone.Equipped));
            Assert.That(change.NewZone, Is.EqualTo(CardZone.InBackpack));

            Assert.That(deck.TryMove(item.Id, CardZone.InHand, owner), Is.False);
            Assert.That(deck.TryPickupBackpack(item.Id, new PlayerId(2), TurnPhase.StartOfTurnPrep, true, false, true), Is.False);
            Assert.That(deck.TryPickupBackpack(item.Id, owner, TurnPhase.Charity, true, false, true), Is.False);
            Assert.That(deck.TryPickupBackpack(item.Id, owner, TurnPhase.StartOfTurnPrep, false, false, true), Is.False);
            Assert.That(deck.TryPickupBackpack(item.Id, owner, TurnPhase.StartOfTurnPrep, true, true, true), Is.False);
            Assert.That(deck.TryPickupBackpack(item.Id, owner, TurnPhase.StartOfTurnPrep, true, false, false), Is.False);
            Assert.That(deck.TryPickupBackpack(item.Id, owner, TurnPhase.PostActionAndTradeGate, true, false, true), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(deck.Cards.Count(card => card.OwnerId == owner && card.Zone == CardZone.InHand), Is.EqualTo(6));
            CardInstance oneShot = deck.Cards.Single(card => card.Definition.Category == CardCategory.OneShot);
            if (oneShot.Zone == CardZone.InDeck)
                deck.Draw(CardDeckType.Treasure, owner, 1);
            Assert.That(deck.TryMove(oneShot.Id, CardZone.InBackpack, owner), Is.False);
        }

        [Test]
        public void Transformation_PreservesPhysicalIdentityAndOriginalDeck()
        {
            var owner = new PlayerId(1);
            var monster = new CardDefinition("monster", "base_game", CardDeckType.Door, CardCategory.Monster);
            var equipment = new CardDefinition("friendly_monster", "base_game", CardDeckType.Treasure, CardCategory.Equipment);
            var deck = new CardDeckEngine(42, new[] { monster }, new DomainEventBus());

            Assert.That(deck.TryRevealDoor(out CardInstance revealed), Is.True);
            CardInstanceId originalId = revealed.Id;
            Assert.That(deck.TryMove(originalId, CardZone.InCombat, null), Is.True);
            Assert.That(deck.TryMove(originalId, CardZone.Equipped, owner), Is.False);
            Assert.That(deck.TryTransformCombatCard(originalId, equipment, owner), Is.True);
            Assert.That(revealed.Id, Is.EqualTo(originalId));
            Assert.That(revealed.Definition, Is.SameAs(equipment));
            Assert.That(revealed.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(revealed.OwnerId, Is.EqualTo(owner));
            Assert.That(deck.TryMove(originalId, CardZone.InDiscard, null), Is.True);
            Assert.That(deck.ReadDiscard(CardDeckType.Door).Single().Id, Is.EqualTo(originalId));
            Assert.That(deck.ReadDiscard(CardDeckType.Treasure), Is.Empty);
        }

        [Test]
        public void Exile_IsTerminalAndDiscardIsLastInFirstOut()
        {
            var player = new PlayerId(1);
            var deck = new CardDeckEngine(42, new[]
            {
                new CardDefinition("door", "base_game", CardDeckType.Door, CardCategory.OneShot, 3)
            }, new DomainEventBus());
            var hand = deck.Draw(CardDeckType.Door, player, 3);
            Assert.That(deck.TryMove(hand[0].Id, CardZone.InDiscard, null), Is.True);
            Assert.That(deck.TryMove(hand[1].Id, CardZone.InDiscard, null), Is.True);
            Assert.That(deck.TryMove(hand[2].Id, CardZone.Resolving, player), Is.True);
            Assert.That(deck.TryMove(hand[2].Id, CardZone.ExiledFromMatch, null), Is.True);
            Assert.That(deck.ReadDiscard(CardDeckType.Door).Select(card => card.Id), Is.EqualTo(new[] { hand[1].Id, hand[0].Id }));

            var draw = deck.Draw(CardDeckType.Door, player, 3);
            Assert.That(draw, Has.Count.EqualTo(2));
            Assert.That(deck.TryMove(hand[2].Id, CardZone.InDiscard, null), Is.False);
            Assert.That(hand[2].Zone, Is.EqualTo(CardZone.ExiledFromMatch));
        }
    }
}
