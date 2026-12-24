using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Infrastructure.Networking
{
    public static partial class MatchWireCodec
    {
        private static void ValidateTradeSides(PlayerId from, PlayerId to, PlayerId viewer, IReadOnlyList<PlayerId> seats)
        {
            if (from == to || !seats.Contains(from) || !seats.Contains(to) || (viewer != from && viewer != to))
                throw new InvalidDataException("Trade state must be scoped to its participants.");
        }

        private static bool IsTradeCardZone(CardZone zone) =>
            zone is CardZone.InHand or CardZone.Equipped or CardZone.InBackpack;

        private static void ValidateOfferCards(IReadOnlyList<VisibleCard> cards, PlayerId owner)
        {
            if (cards.Count > 24 || cards.Any(card => card.OwnerId != owner || !IsTradeCardZone(card.Zone)))
                throw new InvalidDataException("Invalid trade offer cards.");
        }

        private static void WriteLiveTrade(BinaryWriter writer, ClientMatchState state, IReadOnlyList<PlayerId> seats)
        {
            var trade = state.TradeSession;
            writer.Write(trade != null);
            if (trade != null)
            {
                ValidateTradeSides(trade.From, trade.To, state.View.Viewer, seats);
                ValidateOfferCards(trade.FromCards, trade.From);
                ValidateOfferCards(trade.ToCards, trade.To);
                if (trade.Id <= 0 || trade.Revision <= 0 || trade.Notice.Length > 2048 ||
                    trade.FromCards.Concat(trade.ToCards).Select(card => card.Id).Distinct().Count() !=
                    trade.FromCards.Count + trade.ToCards.Count)
                    throw new InvalidDataException("Invalid trade session.");
                writer.Write(trade.Id);
                writer.Write(trade.Revision);
                WriteSeat(writer, trade.From, seats);
                WriteSeat(writer, trade.To, seats);
                writer.Write(trade.FromConfirmed);
                writer.Write(trade.ToConfirmed);
                WriteText(writer, trade.Notice);
                WriteCards(writer, trade.FromCards, seats);
                WriteCards(writer, trade.ToCards, seats);
            }
            if (state.TradeDeliveries.Count > 128 ||
                state.TradeDeliveries.Select(receipt => receipt.Id).Distinct().Count() != state.TradeDeliveries.Count)
                throw new InvalidDataException("Too many or repeated trade receipts.");
            writer.Write((ushort)state.TradeDeliveries.Count);
            foreach (var receipt in state.TradeDeliveries)
            {
                ValidateTradeSides(receipt.From, receipt.To, state.View.Viewer, seats);
                ValidateDelivery(receipt);
                writer.Write(receipt.Id);
                writer.Write(receipt.AgreementId);
                WriteSeat(writer, receipt.From, seats);
                WriteSeat(writer, receipt.To, seats);
                writer.Write((byte)receipt.Status);
                writer.Write(receipt.CreatedTurn);
                WriteText(writer, receipt.Notice);
                WriteCards(writer, new[] { receipt.Card }, seats);
            }
        }

        private static void ValidateDelivery(TradeDeliveryState receipt)
        {
            if (receipt.Id <= 0 || receipt.AgreementId <= 0 || receipt.CreatedTurn < 1 ||
                !Enum.IsDefined(typeof(TradeDeliveryStatus), receipt.Status) || receipt.Notice.Length > 2048 ||
                !IsTradeCardZone(receipt.Card.Zone) ||
                (receipt.Card.OwnerId != receipt.From && receipt.Card.OwnerId != receipt.To))
                throw new InvalidDataException("Invalid trade receipt.");
        }

        private static void ReadLiveTrade(BinaryReader reader, IReadOnlyList<PlayerId> seats, PlayerId viewer,
            out TradeSessionState trade, out TradeDeliveryState[] receipts)
        {
            trade = null;
            if (reader.ReadBoolean())
            {
                int id = reader.ReadInt32();
                int revision = reader.ReadInt32();
                var from = ReadSeat(reader, seats);
                var to = ReadSeat(reader, seats);
                bool fromConfirmed = reader.ReadBoolean();
                bool toConfirmed = reader.ReadBoolean();
                string notice = ReadText(reader, 2048);
                if (!from.HasValue || !to.HasValue || id <= 0 || revision <= 0)
                    throw new InvalidDataException("Invalid trade identity.");
                ValidateTradeSides(from.Value, to.Value, viewer, seats);
                var fromCards = ReadCards(reader, seats);
                var toCards = ReadCards(reader, seats);
                ValidateOfferCards(fromCards, from.Value);
                ValidateOfferCards(toCards, to.Value);
                if (fromCards.Concat(toCards).Select(card => card.Id).Distinct().Count() != fromCards.Count + toCards.Count)
                    throw new InvalidDataException("A card appears on both trade sides.");
                trade = new TradeSessionState(id, revision, from.Value, to.Value, fromCards, toCards,
                    fromConfirmed, toConfirmed, notice);
            }
            int count = reader.ReadUInt16();
            if (count > 128) throw new InvalidDataException("Too many trade receipts.");
            receipts = new TradeDeliveryState[count];
            var seen = new HashSet<long>();
            for (int i = 0; i < count; i++)
            {
                long id = reader.ReadInt64();
                long agreementId = reader.ReadInt64();
                var from = ReadSeat(reader, seats);
                var to = ReadSeat(reader, seats);
                var status = (TradeDeliveryStatus)reader.ReadByte();
                int createdTurn = reader.ReadInt32();
                string notice = ReadText(reader, 2048);
                var cards = ReadCards(reader, seats);
                if (!from.HasValue || !to.HasValue || cards.Count != 1 || !seen.Add(id))
                    throw new InvalidDataException("Invalid trade receipt identity.");
                ValidateTradeSides(from.Value, to.Value, viewer, seats);
                var receipt = new TradeDeliveryState(id, agreementId, from.Value, to.Value, cards[0], status, createdTurn, notice);
                ValidateDelivery(receipt);
                receipts[i] = receipt;
            }
        }
    }
}
