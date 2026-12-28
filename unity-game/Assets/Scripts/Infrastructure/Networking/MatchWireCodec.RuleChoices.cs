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
            WriteSeat(writer, state.DeathLootPicker, seats);
            WriteSeat(writer, state.DeathLootVictim, seats);
            var split = state.PendingExtraSplit;
            writer.Write(split != null);
            if (split != null)
            {
                WriteSeat(writer, split.Owner, seats);
                WriteSeat(writer, split.Helper, seats);
                writer.Write((ushort)Math.Max(0, split.BaseOwnerShare));
                writer.Write((ushort)Math.Max(0, split.BaseHelperShare));
                writer.Write((ushort)Math.Max(0, split.ExtraTreasures));
                writer.Write((ushort)Math.Max(0, split.ProposedHelperExtra));
                writer.Write(split.OwnerAccepted);
                writer.Write(split.HelperAccepted);
                writer.Write(split.Revision);
            }
            var thief = state.PendingThiefRoll;
            writer.Write(thief != null);
            if (thief != null)
            {
                WriteSeat(writer, thief.Thief, seats);
                WriteSeat(writer, thief.Victim, seats);
                WriteCardId(writer, thief.TargetItem.Value);
                WriteText(writer, thief.TargetItemCardId);
                writer.Write((byte)Math.Clamp(thief.Die, 1, 6));
                writer.Write(thief.Revision);
            }
            var generosity = state.PendingGenerosity;
            writer.Write(generosity != null);
            if (generosity != null)
            {
                if (!seats.Contains(generosity.Target) || generosity.Revision < 1 ||
                    generosity.RemainingOpponents.Count < 1 || generosity.RemainingOpponents.Count > seats.Count)
                    throw new InvalidDataException("Invalid Generosity curse decision.");
                WriteSeat(writer, generosity.Target, seats);
                writer.Write((byte)generosity.RemainingOpponents.Count);
                foreach (var opp in generosity.RemainingOpponents)
                {
                    if (!seats.Contains(opp))
                        throw new InvalidDataException("Invalid Generosity opponent seat.");
                    WriteSeat(writer, opp, seats);
                }
                writer.Write(generosity.Revision);
                writer.Write(generosity.OrderConfirmed);
            }
        }

        private static void ReadRuleChoices(BinaryReader reader, IReadOnlyList<PlayerId> seats,
            out PendingTreasureDrawState treasure, out PendingOrcCurseState curse,
            out PlayerId? deathLootPicker, out PlayerId? deathLootVictim,
            out PendingExtraTreasureSplitState extraSplit, out PendingThiefRollState thiefRoll,
            out PendingGenerosityState generosity)
        {
            treasure = null;
            curse = null;
            deathLootPicker = null;
            deathLootVictim = null;
            extraSplit = null;
            thiefRoll = null;
            generosity = null;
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
            deathLootPicker = ReadSeat(reader, seats);
            deathLootVictim = ReadSeat(reader, seats);
            if (reader.ReadBoolean())
            {
                var owner = ReadSeat(reader, seats);
                var helper = ReadSeat(reader, seats);
                int baseOwner = reader.ReadUInt16();
                int baseHelper = reader.ReadUInt16();
                int extra = reader.ReadUInt16();
                int proposed = reader.ReadUInt16();
                bool ownerAcc = reader.ReadBoolean();
                bool helperAcc = reader.ReadBoolean();
                int revision = reader.ReadInt32();
                if (!owner.HasValue || !helper.HasValue || revision < 1 || proposed > extra)
                    throw new InvalidDataException("Invalid extra treasure split.");
                extraSplit = new PendingExtraTreasureSplitState(owner.Value, helper.Value, baseOwner, baseHelper,
                    extra, proposed, ownerAcc, helperAcc, revision);
            }
            if (reader.ReadBoolean())
            {
                var thief = ReadSeat(reader, seats);
                var victim = ReadSeat(reader, seats);
                var item = new CardInstanceId(reader.ReadUInt16());
                string itemCardId = ReadText(reader, 1024);
                int die = reader.ReadByte();
                int revision = reader.ReadInt32();
                if (!thief.HasValue || !victim.HasValue || item.Value == 0 || die < 1 || die > 6 || revision < 1)
                    throw new InvalidDataException("Invalid thief roll.");
                thiefRoll = new PendingThiefRollState(thief.Value, victim.Value, item, itemCardId, die, revision);
            }
            if (reader.ReadBoolean())
            {
                var target = ReadSeat(reader, seats);
                int count = reader.ReadByte();
                if (!target.HasValue || count < 1 || count > seats.Count)
                    throw new InvalidDataException("Invalid Generosity curse decision.");
                var remaining = new PlayerId[count];
                for (int i = 0; i < count; i++)
                {
                    var opp = ReadSeat(reader, seats);
                    if (!opp.HasValue)
                        throw new InvalidDataException("Invalid Generosity opponent seat.");
                    remaining[i] = opp.Value;
                }
                int revision = reader.ReadInt32();
                if (revision < 1)
                    throw new InvalidDataException("Invalid Generosity curse revision.");
                bool orderConfirmed = reader.ReadBoolean();
                generosity = new PendingGenerosityState(target.Value, remaining, revision, orderConfirmed);
            }
        }
    }
}
