using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class P6DeckDecisionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static MatchServer Start()
        {
            var server = LobbySessionStateTests.CreateServer();
            var host = new PlayerId(1);
            server.Lobby.TryJoin(new PlayerId(2)); server.Lobby.TryJoin(new PlayerId(3));
            Assert.That(server.Lobby.TrySetRules(host, new[] { "base_game", "unnatural_axe" }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, host, new PlayerId(2), new PlayerId(3));
            Assert.That(server.TryStartPrepared(host, 23), Is.True);
            return server;
        }
        private static CardDeckEngine Deck(MatchServer server) => (CardDeckEngine)
            typeof(MatchServer).GetField("_deck", Private).GetValue(server);
        private static CardInstance Give(MatchServer server, PlayerId actor, string handler)
        {
            var deck = Deck(server);
            var card = deck.Cards.First(c => c.Definition.SpecialHandlerId == handler);
            if (card.Zone == CardZone.InDeck)
            {
                var pile = typeof(CardDeckEngine).GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure", Private).GetValue(deck);
                ((IList)pile.GetType().GetField("_deck", Private).GetValue(pile)).Remove(card);
            }
            typeof(CardInstance).GetMethod("Move", Private).Invoke(card, new object[] { CardZone.InHand, (PlayerId?)actor, card.Definition });
            return card;
        }

        [Test]
        public void NormalCommandMapIsPrivateBlocksDoorAndAppliesExactOrderOnce()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            var other = server.Lobby.Seats.First(s => s.Id != actor).Id;
            var map = Give(server, actor, "find_a_map_peek_reorder_3");
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.OpenMapPreview, map.Id)), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.OpenMapPreview, map.Id)), Is.True);
            var preview = server.CreateClientState(actor).View.PrivateDoorPeek.Select(c => c.Id).ToArray();
            Assert.That(preview.Length, Is.EqualTo(3));
            Assert.That(server.CreateClientState(other).View.PrivateDoorPeek, Is.Empty);
            Assert.That(server.GetMandatoryChoiceActor(), Is.EqualTo(actor));
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.False);
            var reverse = preview.Reverse().Select(id => new MatchCardSelection(id)).ToArray();
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.ApplyMapOrder, cards: reverse)), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ApplyMapOrder,
                cards: new[] { reverse[0], reverse[0], reverse[1] })), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ApplyMapOrder, cards: reverse)), Is.True);
            Assert.That(map.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CreateClientState(actor).View.PrivateDoorPeek, Is.Empty);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ApplyMapOrder, cards: reverse)), Is.False);
            Assert.That(Deck(server).Draw(CardDeckType.Door, actor, 3).Select(c => c.Id), Is.EqualTo(preview.Reverse()));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void SmallDeckMapCanFinishAndCancelCannotRestoreSpentInformation(int remaining)
        {
            using var server = Start(); var actor = server.ActiveTurnPlayer.Value;
            var map = Give(server, actor, "find_a_map_peek_reorder_3");
            var deck = Deck(server);
            deck.Draw(CardDeckType.Door, actor, deck.DeckCount(CardDeckType.Door) - remaining);
            Assert.That(server.TryPlayMap(actor, map.Id), Is.True);
            Assert.That(server.CreateClientState(actor).View.PrivateDoorPeek.Count, Is.EqualTo(remaining));
            var expected = server.CreateClientState(actor).View.PrivateDoorPeek.Select(c => c.Id).ToArray();
            if (remaining == 0)
                Assert.That(server.TryConfirmMapOrder(actor, Array.Empty<CardInstanceId>()), Is.True);
            else Assert.That(server.TryCancelMapOrder(actor), Is.True);
            Assert.That(map.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.TryPlayMap(actor, map.Id), Is.False);
            Assert.That(deck.Draw(CardDeckType.Door, actor, remaining).Select(c => c.Id), Is.EqualTo(expected));
        }

        [Test]
        public void StaleMapCannotReorderButCanCancelAndCloseWithoutRefund()
        {
            using var server = Start(); var actor = server.ActiveTurnPlayer.Value;
            var map = Give(server, actor, "find_a_map_peek_reorder_3");
            Assert.That(server.TryPlayMap(actor, map.Id), Is.True);
            var ids = server.CreateClientState(actor).View.PrivateDoorPeek.Select(c => c.Id).ToArray();
            Deck(server).Draw(CardDeckType.Door, actor, 1);
            Assert.That(server.TryConfirmMapOrder(actor, ids), Is.False);
            Assert.That(server.TryCancelMapOrder(actor), Is.True);
            Assert.That(server.IsMapDecisionPending, Is.False);
            Assert.That(map.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [TestCase(CardDeckType.Door)] [TestCase(CardDeckType.Treasure)]
        public void DowsingCanChooseOldestCardBeyondNineteenAndConsumesExactlyOnce(CardDeckType type)
        {
            using var server = Start(); var actor = server.ActiveTurnPlayer.Value;
            var wand = Give(server, actor, "retrieve_any_card_from_discard");
            var deck = Deck(server);
            var cards = deck.Draw(type, actor, 25).ToArray();
            Assert.That(cards.Length, Is.EqualTo(25));
            foreach (var card in cards) Assert.That(deck.TryMove(card.Id, CardZone.InDiscard, null), Is.True);
            Assert.That(server.TryPlaySpecialCard(actor, wand.Id, cards[0].Id), Is.True);
            Assert.That(wand.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(cards[0].Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(cards[0].OwnerId, Is.EqualTo(actor));
            Assert.That(server.TryPlaySpecialCard(actor, wand.Id, cards[1].Id), Is.False);
        }
    }
}
