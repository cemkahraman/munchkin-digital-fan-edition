using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Infrastructure.Networking
{
    public static partial class MatchWireCodec
    {
        private static void WriteRuleChoices(BinaryWriter writer, ClientMatchState state, IReadOnlyList<PlayerId> seats)
        {
            var treasure = state.PendingTreasureDraw;
            writer.Write(treasure != null);
            if (treasure != null)
            {
                if (!seats.Contains(treasure.Recipient) || treasure.Remaining < 1 || treasure.Remaining > 512 || treasure.Revision < 1 ||
                    (treasure.CanResurrect && !treasure.ResurrectCard.HasValue))
                    throw new InvalidDataException("Invalid open treasure decision.");
                WriteSeat(writer, treasure.Recipient, seats);
                writer.Write((ushort)treasure.Remaining);
                writer.Write(treasure.CanResurrect);
                writer.Write(treasure.Revision);
                WriteCards(writer, treasure.ResurrectCard.HasValue ? new[] { treasure.ResurrectCard.Value } : Array.Empty<VisibleCard>(), seats);
            }
            var curse = state.PendingOrcCurse;
            writer.Write(curse != null);
            if (curse != null)
            {
                if (!seats.Contains(curse.Source) || !seats.Contains(curse.Target) || curse.Revision < 1)
                    throw new InvalidDataException("Invalid Orc curse decision.");
                WriteSeat(writer, curse.Source, seats);
                WriteSeat(writer, curse.Target, seats);
                writer.Write(curse.Revision);
                writer.Write(curse.CanPay);
                WriteCardId(writer, curse.ChosenTarget.Value);
                WriteCards(writer, new[] { curse.Curse }, seats);
            }
        }

        private static void ReadRuleChoices(BinaryReader reader, IReadOnlyList<PlayerId> seats,
            out PendingTreasureDrawState treasure, out PendingOrcCurseState curse)
        {
            treasure = null;
            curse = null;
            if (reader.ReadBoolean())
            {
                var recipient = ReadSeat(reader, seats);
                int remaining = reader.ReadUInt16();
                bool canResurrect = reader.ReadBoolean();
                int revision = reader.ReadInt32();
                var cards = ReadCards(reader, seats);
                if (!recipient.HasValue || remaining < 1 || remaining > 512 || revision < 1 || cards.Count > 1 ||
                    (canResurrect && cards.Count != 1) || cards.Any(card => card.Zone != CardZone.InDiscard ||
                        card.DeckType != CardDeckType.Treasure || card.OwnerId.HasValue))
                    throw new InvalidDataException("Invalid open treasure decision.");
                treasure = new PendingTreasureDrawState(recipient.Value, remaining, canResurrect, revision,
                    cards.Count == 0 ? (VisibleCard?)null : cards[0]);
            }
            if (reader.ReadBoolean())
            {
                var source = ReadSeat(reader, seats);
                var target = ReadSeat(reader, seats);
                int revision = reader.ReadInt32();
                bool canPay = reader.ReadBoolean();
                var chosen = new CardInstanceId(reader.ReadUInt16());
                var cards = ReadCards(reader, seats);
                if (!source.HasValue || !target.HasValue || revision < 1 || cards.Count != 1 ||
                    cards[0].Zone is CardZone.InDeck or CardZone.InDiscard or CardZone.ExiledFromMatch)
                    throw new InvalidDataException("Invalid Orc curse decision.");
                curse = new PendingOrcCurseState(source.Value, target.Value, cards[0], chosen, revision, canPay);
            }
        }
    }
}
