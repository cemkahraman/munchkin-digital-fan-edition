using System.Linq;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class TradeGateAndCharityPhaseTests
    {
        [Test]
        public void DeliveryLockRejectsTheTransitionWithoutMovingCards()
        {
            var (turn, deck, bus) = OpenPostActionGate();
            PlayerId donor = turn.ActivePlayer;
            TradeDeliveryBlockedEvent? rejection = null;
            bus.Subscribe((in TradeDeliveryBlockedEvent value) => rejection = value);
            var before = deck.Cards.Select(card => card.Zone).ToArray();

            Assert.That(turn.TryBeginCharity(donor, 1, false), Is.False);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(deck.Cards.Select(card => card.Zone), Is.EqualTo(before));
            Assert.That(rejection?.Player, Is.EqualTo(donor));
            Assert.That(rejection?.PendingDeliveries, Is.EqualTo(1));

            Assert.That(turn.TryBeginCharity(donor, 0, false), Is.True);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.Charity));
        }

        [Test]
        public void OnlyHandCardsCountAndTheDwarfLimitRecomputes()
        {
            var (turn, deck, _) = OpenPostActionGate();
            PlayerId donor = turn.ActivePlayer;
            foreach (CardInstance card in deck.Cards.Where(card => card.OwnerId == donor &&
                card.Definition.Category == CardCategory.Equipment).Take(2))
                Assert.That(deck.TryMove(card.Id, CardZone.InBackpack, donor), Is.True);

            Assert.That(CharityPhaseResolver.CountExcess(deck.Cards, donor, true), Is.Zero);
            Assert.That(CharityPhaseResolver.CountExcess(deck.Cards, donor, false), Is.EqualTo(1));
            Assert.That(CharityPhaseResolver.AllowsSaleOrBackpackPlacement(TurnPhase.Charity), Is.False);
            Assert.That(CharityPhaseResolver.AllowsSaleOrBackpackPlacement(TurnPhase.PostActionAndTradeGate), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ValidDistributionMayConcentrateOnOneTiedRecipient(bool donorAlsoLowest)
        {
            var (turn, deck, _) = OpenPostActionGate();
            PlayerId donor = turn.ActivePlayer;
            var others = TurnPhaseStateMachineTests.Seats.Where(seat => seat != donor).ToArray();
            var seats = new[]
            {
                new CharitySeat(donor, donorAlsoLowest ? 3 : 7), new CharitySeat(others[0], 3),
                new CharitySeat(others[1], 3), new CharitySeat(others[2], 1, isDead: true)
            };
            Assert.That(turn.TryBeginCharity(donor, 0, false), Is.True);
            var excess = deck.Cards.Where(card => card.Zone == CardZone.InHand && card.OwnerId == donor).Take(3).ToArray();

            Assert.That(CharityPhaseResolver.TryDistribute(deck, turn, donor, false, seats,
                excess.Select((card, index) => new CharityDistribution(card.Id, index == 0 ? others[2] : others[0])).ToArray()),
                Is.False);
            Assert.That(excess.All(card => card.OwnerId == donor), Is.True);

            Assert.That(CharityPhaseResolver.TryDistribute(deck, turn, donor, false, seats,
                excess.Select(card => new CharityDistribution(card.Id, others[0])).ToArray()), Is.True);
            Assert.That(excess.All(card => card.OwnerId == others[0]), Is.True);
            Assert.That(turn.TryFinishCharity(donor, false), Is.True);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.TurnEndAutosave));
        }

        [Test]
        public void ZeroExcessCompletesCharityWithoutDistribution()
        {
            var (turn, deck, _) = OpenPostActionGate();
            PlayerId donor = turn.ActivePlayer;
            foreach (CardInstance card in deck.Cards.Where(card => card.Zone == CardZone.InHand && card.OwnerId == donor).Take(3))
                Assert.That(deck.TryMove(card.Id, CardZone.InDiscard, null), Is.True);

            Assert.That(turn.TryBeginCharity(donor, 0, false), Is.True);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.TurnEndAutosave));
        }

        private static (TurnStateMachine turn, CardDeckEngine deck, DomainEventBus bus) OpenPostActionGate()
        {
            var fixture = TurnPhaseStateMachineTests.Create(CardCategory.Monster);
            Assert.That(fixture.turn.TryKickOpenTheDoor(fixture.turn.ActivePlayer, out _), Is.True);
            Assert.That(fixture.turn.TryFinishCombat(), Is.True);
            return fixture;
        }
    }
}
