using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Cards
{
    public sealed class CardVisibilityPrivacyTests
    {
        [Test]
        public void FourSeats_SeeOwnHandAndOtherCountsButNeverHiddenIdentities()
        {
            var deck = new CardDeckEngine(42, new[]
            {
                new CardDefinition("door", "base_game", CardDeckType.Door, CardCategory.Monster, 20),
                new CardDefinition("treasure", "base_game", CardDeckType.Treasure, CardCategory.Equipment, 20)
            }, new DomainEventBus());
            var players = Enumerable.Range(1, 4).Select(number => new PlayerId(number)).ToArray();
            deck.DealInitialHands(players);
            Assert.That(deck.TryRevealDoor(out CardInstance tableCard), Is.True);
            var projector = new CardVisibilityProjector();

            foreach (PlayerId player in players)
            {
                ClientViewState view = projector.Project(deck.Cards, player);
                Assert.That(view.Viewer, Is.EqualTo(player));
                Assert.That(view.Cards.Where(card => card.Zone == CardZone.InHand).Select(card => card.Id),
                    Is.EquivalentTo(deck.Cards.Where(card => card.Zone == CardZone.InHand && card.OwnerId == player).Select(card => card.Id)));
                Assert.That(view.HandCounts.Count, Is.EqualTo(4));
                Assert.That(view.HandCounts.Values, Is.All.EqualTo(8));
                Assert.That(view.Cards.Any(card => card.Zone == CardZone.InDeck), Is.False);
                Assert.That(view.Cards.Any(card => card.Id == tableCard.Id), Is.True);
            }
        }

        [Test]
        public void MapPeek_OnlyOwnerCanViewAndApplyTheExactPermutationOnce()
        {
            var actor = new PlayerId(2);
            var host = new PlayerId(1);
            var deck = CreateMapDeck(actor, out CardInstance map);
            var service = new PrivateDeckPeekService(deck);
            var projector = new CardVisibilityProjector();
            Assert.That(service.TryOpen(host, map.Id), Is.False);
            Assert.That(service.TryOpen(actor, map.Id), Is.True);

            ClientViewState ownerView = projector.Project(deck.Cards, actor, service);
            var ids = ownerView.PrivateDoorPeek.Select(card => card.Id).ToArray();
            Assert.That(ids, Has.Length.EqualTo(3));
            foreach (PlayerId other in new[] { host, new PlayerId(3), new PlayerId(4) })
                Assert.That(projector.Project(deck.Cards, other, service).PrivateDoorPeek, Is.Empty);
            Assert.That(ownerView.Cards.Any(card => ids.Contains(card.Id)), Is.False);
            var reverse = ids.Reverse().ToArray();
            Assert.That(service.TryApply(host, reverse), Is.False);
            Assert.That(service.TryApply(actor, new[] { ids[0], ids[1], ids[1] }), Is.False);
            Assert.That(service.TryApply(actor, new[] { ids[0], ids[1], map.Id }), Is.False);
            Assert.That(service.TryApply(actor, reverse), Is.True);
            Assert.That(service.GetPreview(actor), Is.Empty);
            Assert.That(service.TryApply(actor, reverse), Is.False);
            Assert.That(service.TryOpen(actor, map.Id), Is.False);

            var drawn = deck.Draw(CardDeckType.Door, actor, 3);
            Assert.That(drawn.Select(card => card.Id), Is.EqualTo(reverse));
        }

        [Test]
        public void MapPeek_ConcurrentDrawInvalidatesThePreviewBeforeApplyingOrder()
        {
            var actor = new PlayerId(2);
            var deck = CreateMapDeck(actor, out CardInstance map);
            var service = new PrivateDeckPeekService(deck);
            Assert.That(service.TryOpen(actor, map.Id), Is.True);
            var reverse = service.GetPreview(actor).Select(card => card.Id).Reverse().ToArray();

            deck.Draw(CardDeckType.Door, new PlayerId(3), 1);

            Assert.That(service.GetPreview(actor), Is.Empty);
            Assert.That(service.TryApply(actor, reverse), Is.False);
            Assert.That(service.TryOpen(actor, map.Id), Is.False);
        }

        private static CardDeckEngine CreateMapDeck(PlayerId actor, out CardInstance map)
        {
            var mapDefinition = new CardDefinition("db_find_a_map", "unnatural_axe", CardDeckType.Door,
                CardCategory.Special, specialHandlerId: "find_a_map_peek_reorder_3");
            var ordinary = new CardDefinition("door", "base_game", CardDeckType.Door, CardCategory.Monster, 9);
            var deck = new CardDeckEngine(42, new[] { ordinary, mapDefinition }, new DomainEventBus());
            do
            {
                map = deck.Draw(CardDeckType.Door, actor, 1).Single();
            } while (map.Definition != mapDefinition);
            Assert.That(deck.DeckCount(CardDeckType.Door), Is.GreaterThanOrEqualTo(3));
            Assert.That(deck.TryMove(map.Id, CardZone.Resolving, actor), Is.True);
            return deck;
        }
    }
}
