using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Networking
{
    public sealed class TradeWireStateTests
    {
        private static readonly PlayerId A = new PlayerId(1), B = new PlayerId(2), C = new PlayerId(3);

        private static ClientMatchState State(PlayerId viewer, TradeSessionState session, IEnumerable<TradeDeliveryState> deliveries)
        {
            var seats = new[] {
                new ClientSeatState(A, "A", false, 2, true, 3, 2, false, 0, halflingSaleAvailable: true),
                new ClientSeatState(B, "B", false, 1, true, 2, 0, false, 0),
                new ClientSeatState(C, "C", false, 1, true, 1, 0, false, 0)
            };
            var view = new ClientViewState(viewer, Array.Empty<VisibleCard>(),
                new Dictionary<PlayerId, int> { [A] = 4, [B] = 5, [C] = 6 }, Array.Empty<VisibleCard>());
            return new ClientMatchState(view, seats, TurnPhase.StartOfTurnPrep, A, 7, 0, 0,
                tradeSession: session, tradeDeliveries: deliveries);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void OnlyExplicitOfferedPrivateFacesRoundtripOutsideTheNormalHandProjection(int viewerId)
        {
            var aCard = new VisibleCard(new CardInstanceId(11), "class_in_hand", A, CardZone.InHand, CardDeckType.Door);
            var bCard = new VisibleCard(new CardInstanceId(12), "equipped_item", B, CardZone.Equipped, CardDeckType.Treasure);
            var trade = new TradeSessionState(9, 17, A, B, new[] { aCard }, new[] { bCard }, true, false, "Teklif");
            var receipt = new TradeDeliveryState(3, 2, B, A, bCard, TradeDeliveryStatus.Pending, 6, "Sıra bekleniyor");
            var bytes = MatchWireCodec.WriteState(State(new PlayerId(viewerId), trade, new[] { receipt }));
            Assert.That(MatchWireCodec.TryReadState(bytes, out var copy), Is.True);
            Assert.That(copy.View.Cards, Is.Empty, "An offered opponent card must not enter ordinary hand visibility.");
            Assert.That(copy.TradeSession.Revision, Is.EqualTo(17));
            Assert.That(copy.TradeSession.FromCards.Single().CardId, Is.EqualTo("class_in_hand"));
            Assert.That(copy.TradeSession.ToCards.Single().Id, Is.EqualTo(bCard.Id));
            Assert.That(copy.TradeSession.FromConfirmed, Is.True);
            Assert.That(copy.TradeSession.ToConfirmed, Is.False);
            Assert.That(copy.TradeDeliveries.Single().Status, Is.EqualTo(TradeDeliveryStatus.Pending));
            Assert.That(copy.Seats.Single(s => s.Id == A).Gender, Is.EqualTo(2));
            Assert.That(copy.Seats.Single(s => s.Id == A).HalflingSaleAvailable, Is.True);
        }

        [Test]
        public void ThirdSeatCannotBeSentTheNegotiationOrAPrivateReceipt()
        {
            var card = new VisibleCard(new CardInstanceId(11), "secret_curse", A, CardZone.InHand, CardDeckType.Door);
            var trade = new TradeSessionState(1, 1, A, B, new[] { card }, null, false, false);
            Assert.Throws<InvalidDataException>(() => MatchWireCodec.WriteState(State(C, trade, null)));
            var receipt = new TradeDeliveryState(1, 1, A, B, card, TradeDeliveryStatus.Pending, 1);
            Assert.Throws<InvalidDataException>(() => MatchWireCodec.WriteState(State(C, null, new[] { receipt })));
        }

        [Test]
        public void MoreThanThirtyTwoPendingCardsAreNotDroppedByTheWireFormat()
        {
            var receipts = Enumerable.Range(1, 64).Select(i => new TradeDeliveryState(i, 1, A, B,
                new VisibleCard(new CardInstanceId(i), "card_" + i, A, CardZone.InBackpack, CardDeckType.Treasure),
                TradeDeliveryStatus.Pending, 1)).ToArray();
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(State(A, null, receipts)), out var copy), Is.True);
            Assert.That(copy.TradeDeliveries.Count, Is.EqualTo(64));
            Assert.That(copy.TradeDeliveries.Last().Card.Id.Value, Is.EqualTo(64));
        }

        [Test]
        public void CountdownRoundingKeepsPrivateTradesAndReceiptsForTheNetworkTick()
        {
            var card = new VisibleCard(new CardInstanceId(11), "offered", A, CardZone.InHand, CardDeckType.Door);
            var trade = new TradeSessionState(1, 2, A, B, new[] { card }, null, true, false);
            var receipt = new TradeDeliveryState(1, 1, B, A,
                new VisibleCard(new CardInstanceId(12), "pending", B, CardZone.InBackpack, CardDeckType.Treasure),
                TradeDeliveryStatus.Pending, 1);
            var rounded = State(A, trade, new[] { receipt }).WithClocks(7000, 9000);
            Assert.That(rounded.TradeSession, Is.SameAs(trade));
            Assert.That(rounded.TradeDeliveries.Single().Id, Is.EqualTo(1));
            Assert.That(rounded.ReactionRemaining, Is.EqualTo(7000));
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(rounded), out var copy), Is.True);
            Assert.That(copy.TradeSession.Revision, Is.EqualTo(2));
            Assert.That(copy.TradeDeliveries.Count, Is.EqualTo(1));
        }

        [Test]
        public void LiveTradeCommandsPreserveRevisionAndMultipleSelections()
        {
            var command = new MatchCommand(MatchCommandKind.UpdateTradeOffer, value: 12,
                cards: new[] { new MatchCardSelection(new CardInstanceId(17)), new MatchCardSelection(new CardInstanceId(18)) });
            var ids = new[] { A, B, C };
            Assert.That(MatchWireCodec.TryReadCommand(MatchWireCodec.WriteCommand(command, 5, ids), ids,
                out var copy, out uint sequence), Is.True);
            Assert.That(copy.Kind, Is.EqualTo(MatchCommandKind.UpdateTradeOffer));
            Assert.That(copy.Value, Is.EqualTo(12));
            Assert.That(copy.Cards.Select(c => c.Card.Value), Is.EqualTo(new[] { 17, 18 }));
            Assert.That(sequence, Is.EqualTo(5));
        }
    }
}
