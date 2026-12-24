using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Networking
{
    public sealed class TradeWireBudgetTests
    {
        [Test]
        public void FullCatalogWithMaximumPendingTradesAndRecentMovementsFitsTheBoundedStatePacket()
        {
            var catalog = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            var deck = new CardDeckEngine(23, catalog, new DomainEventBus());
            var all = deck.Cards.OrderByDescending(card => Encoding.UTF8.GetByteCount(card.Definition.CardId)).ToArray();
            Assert.That(all.Length, Is.EqualTo(276));
            var viewer = new PlayerId(1); var other = new PlayerId(2); var active = new PlayerId(3);
            var fromOffer = all.Take(24).Select(card => Face(card, viewer, CardZone.InHand)).ToArray();
            var toOffer = all.Skip(24).Take(24).Select(card => Face(card, other, CardZone.InHand)).ToArray();
            var pendingCards = all.Skip(48).Take(96).Select(card => Face(card, viewer, CardZone.InHand)).ToArray();
            var discards = all.Skip(144).Select(card => Face(card, null, CardZone.InDiscard)).ToArray();
            var ownHand = fromOffer.Concat(pendingCards).ToArray();
            var visible = ownHand.Concat(discards).ToArray();
            var ids = Enumerable.Range(1, 6).Select(value => new PlayerId(value)).ToArray();
            var seats = ids.Select(id => new ClientSeatState(id, new string('中', 32), false, 1, true, 1, 0, false, 0)).ToArray();
            var counts = ids.ToDictionary(id => id, id => id == viewer ? ownHand.Length : id == other ? 24 : 0);
            var doorCounts = ids.ToDictionary(id => id, id => id == viewer ? ownHand.Count(c => c.DeckType == CardDeckType.Door) :
                id == other ? toOffer.Count(c => c.DeckType == CardDeckType.Door) : 0);
            var treasureCounts = ids.ToDictionary(id => id, id => counts[id] - doorCounts[id]);
            const string pendingNotice = "Kendi turunda, Kapı çekmeden önce teslim edilecek.";
            const string historyNotice = "Teslimden önce kart çalındı, kayboldu veya geçersiz hale geldi.";
            var receipts = pendingCards.Select((card, index) => new TradeDeliveryState(index + 1, index + 1,
                    viewer, other, card, TradeDeliveryStatus.Pending, 1, pendingNotice))
                .Concat(fromOffer.Take(16).Select((card, index) => new TradeDeliveryState(index + 97, index + 97,
                    viewer, other, card, TradeDeliveryStatus.Failed, 1, historyNotice))).ToArray();
            // These 64 distinct visible hand cards can be recent cross-owner gifts; no hidden opponent hand is projected.
            var movements = ownHand.Take(64).Select((card, index) => new CardMovementState(index + 1,
                card.DeckType, CardZone.InHand, CardZone.InHand, other, viewer, card)).ToArray();
            var piles = new[] { CardDeckType.Door, CardDeckType.Treasure }.Select(kind =>
            {
                var entries = discards.Where(card => card.DeckType == kind).ToArray();
                return new PublicPileState(kind, 0, entries.Length, entries.FirstOrDefault(), 100);
            }).ToArray();
            // A completed combat may remain visible while a post-action trade is negotiated.
            var monster = all.First(card => card.Definition.Category == CardCategory.Monster);
            var combat = new CombatState(1, active, monster.Id, CombatStage.Won, 100, 10, true, 2, 6,
                2, 5, new string('x', 1024), helper: ids[3], helperTreasureShare: 2,
                victoryPassedMask: 63, helpRequested: true,
                helpOffers: ids.Where(id => id != active).Select(id => new CombatHelpOffer(id, 1)),
                escapeIndex: 12, escapeCount: 12,
                escapeRolls: Enumerable.Range(1, 12).Select(index => new CombatEscapeRoll(
                    index % 2 == 0 ? active : ids[3], monster.Id,
                    all.OrderByDescending(c => Encoding.UTF8.GetByteCount(c.Definition.TitleTr)).First().Definition.TitleTr,
                    3, -1, false)));
            var state = new ClientMatchState(new ClientViewState(viewer, visible, counts, Array.Empty<VisibleCard>(),
                    doorCounts, treasureCounts), seats, TurnPhase.PostActionAndTradeGate, active, 100, 0, 0,
                combat: combat, piles: piles, notice: new string('y', 1024), movements: movements,
                tradeSession: new TradeSessionState(1, 100, viewer, other, fromOffer, toOffer, true, false,
                    "Teklif değişti. Her iki tarafın yeni teklifi onaylaması gerekiyor."), tradeDeliveries: receipts);
            byte[] packet = MatchWireCodec.WriteState(state);
            TestContext.WriteLine("P567 bounded trade and escape state bytes=" + packet.Length + "/" + PacketGuardAndRateLimiter.MaxPacketBytes);
            Assert.That(packet.Length, Is.LessThanOrEqualTo(PacketGuardAndRateLimiter.MaxPacketBytes));
            Assert.That(MatchWireCodec.TryReadState(packet, out var copy), Is.True);
            Assert.That(copy.TradeDeliveries.Count, Is.EqualTo(112));
            Assert.That(copy.TradeDeliveries.Count(receipt => receipt.Status == TradeDeliveryStatus.Pending), Is.EqualTo(96));
            Assert.That(copy.TradeSession.FromCards.Count + copy.TradeSession.ToCards.Count, Is.EqualTo(48));
            Assert.That(copy.Movements.Count, Is.EqualTo(64));
            Assert.That(copy.Combat.EscapeRolls.Count, Is.EqualTo(12));
        }

        private static VisibleCard Face(CardInstance card, PlayerId? owner, CardZone zone) =>
            new VisibleCard(card.Id, card.Definition.CardId, owner, zone, card.DeckType);
    }
}
