using System;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Cards
{
    public sealed class DeckLifecycleTests
    {
        [TestCase(false, 3, 83, 61)]
        [TestCase(false, 4, 79, 57)]
        [TestCase(false, 5, 75, 53)]
        [TestCase(false, 6, 71, 49)]
        [TestCase(true, 3, 147, 105)]
        [TestCase(true, 4, 143, 101)]
        [TestCase(true, 5, 139, 97)]
        [TestCase(true, 6, 135, 93)]
        public void RealCatalog_DealsFourOfEachDeckToEveryPlayer(bool deliBalta, int count, int doors, int treasures)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var packages = deliBalta ? new[] { "base_game", "unnatural_axe" } : new[] { "base_game" };
            var deck = new CardDeckEngine(918273645, loader.LoadAndValidate(packages, true), new DomainEventBus());
            var players = Enumerable.Range(1, count).Select(index => new PlayerId(index)).ToArray();

            deck.DealInitialHands(players);

            foreach (PlayerId player in players)
            {
                var hand = deck.Cards.Where(card => card.Zone == CardZone.InHand && card.OwnerId == player).ToArray();
                Assert.That(hand.Count(card => card.DeckType == CardDeckType.Door), Is.EqualTo(4));
                Assert.That(hand.Count(card => card.DeckType == CardDeckType.Treasure), Is.EqualTo(4));
            }

            Assert.That(deck.DeckCount(CardDeckType.Door), Is.EqualTo(doors));
            Assert.That(deck.DeckCount(CardDeckType.Treasure), Is.EqualTo(treasures));
            Assert.That(deck.ShuffleCounter(CardDeckType.Door), Is.Zero);
            Assert.That(deck.ShuffleCounter(CardDeckType.Treasure), Is.Zero);
            Assert.That(deck.Cards.Select(card => card.Id).Distinct().Count(), Is.EqualTo(deck.Cards.Count));
            Assert.Throws<InvalidOperationException>(() => deck.DealInitialHands(players));
        }

        [Test]
        public void MultiDraw_RefillsFromDiscardAndNeverMixesActiveCardsIntoDeck()
        {
            CardDeckEngine first = PrepareReshuffle();
            CardDeckEngine second = PrepareReshuffle();
            var firstDraw = first.Draw(CardDeckType.Treasure, new PlayerId(2), 3);
            var secondDraw = second.Draw(CardDeckType.Treasure, new PlayerId(2), 3);

            Assert.That(firstDraw.Select(card => card.Id), Is.EqualTo(secondDraw.Select(card => card.Id)));
            Assert.That(firstDraw, Has.Count.EqualTo(3));
            Assert.That(first.ShuffleCounter(CardDeckType.Treasure), Is.EqualTo(1));
            Assert.That(first.Cards.Count(card => card.Zone == CardZone.InCombat), Is.EqualTo(2));
            Assert.That(first.Cards.Count(card => card.Zone == CardZone.Resolving), Is.EqualTo(1));
            Assert.That(first.Cards.Count(card => card.Zone == CardZone.ExiledFromMatch), Is.EqualTo(1));
            Assert.That(first.ReadDiscard(CardDeckType.Treasure), Is.Empty);

            first.Draw(CardDeckType.Treasure, new PlayerId(2), 1);
            Assert.That(first.ShuffleCounter(CardDeckType.Treasure), Is.EqualTo(1));
        }

        [Test]
        public void EmptyDeckAndDiscard_ReturnsNoCardsAndPublishesActionLogEvent()
        {
            var player = new PlayerId(1);
            var bus = new DomainEventBus();
            CardDrawUnavailableEvent? unavailable = null;
            using var subscription = bus.Subscribe((in CardDrawUnavailableEvent effect) => unavailable = effect);
            var deck = new CardDeckEngine(42, Array.Empty<CardDefinition>(), bus);

            Assert.That(deck.Draw(CardDeckType.Door, player, 1), Is.Empty);
            Assert.That(deck.Cards, Is.Empty);
            Assert.That(deck.ShuffleCounter(CardDeckType.Door), Is.Zero);
            Assert.That(unavailable.HasValue, Is.True);
            Assert.That(unavailable.Value.PlayerId, Is.EqualTo(player));
            Assert.That(unavailable.Value.MessageKey, Is.EqualTo("log.deck_and_discard_empty"));
        }

        [Test]
        public void RngState_RestoresTheExactSubsequentStream()
        {
            var original = new SeededRng(918273645);
            for (int index = 0; index < 8; index++)
                original.NextInt(13);
            ulong snapshot = original.State;
            uint[] expected = Enumerable.Range(0, 20).Select(_ => original.NextUInt32()).ToArray();

            var restored = new SeededRng(1);
            restored.RestoreState(snapshot);

            Assert.That(Enumerable.Range(0, 20).Select(_ => restored.NextUInt32()), Is.EqualTo(expected));
            Assert.Throws<ArgumentOutOfRangeException>(() => restored.NextInt(0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new CardDeckEngine(0, Array.Empty<CardDefinition>(), new DomainEventBus()));
        }

        private static CardDeckEngine PrepareReshuffle()
        {
            var player = new PlayerId(1);
            var definitions = new[]
            {
                new CardDefinition("treasure", "base_game", CardDeckType.Treasure, CardCategory.OneShot, 10)
            };
            var deck = new CardDeckEngine(918273645, definitions, new DomainEventBus());
            var cards = deck.Draw(CardDeckType.Treasure, player, 9);
            for (int index = 0; index < 5; index++)
                Assert.That(deck.TryMove(cards[index].Id, CardZone.InDiscard, null), Is.True);
            for (int index = 5; index < 7; index++)
                Assert.That(deck.TryMove(cards[index].Id, CardZone.InCombat, player), Is.True);
            Assert.That(deck.TryMove(cards[7].Id, CardZone.Resolving, player), Is.True);
            Assert.That(deck.TryMove(cards[8].Id, CardZone.Resolving, player), Is.True);
            Assert.That(deck.TryMove(cards[8].Id, CardZone.ExiledFromMatch, null), Is.True);
            return deck;
        }
    }
}
