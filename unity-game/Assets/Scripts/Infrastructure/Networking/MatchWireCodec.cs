using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Munchkin.Foundation.Contracts;
using Unity.Netcode;

namespace Munchkin.Infrastructure.Networking
{
    /// <summary>Checks the RPC byte count before allocating a variable-length command body.</summary>
    public struct BoundedCommandPacket : INetworkSerializable
    {
        public byte[] Payload { get; private set; }
        public BoundedCommandPacket(byte[] payload)
        {
            if (payload == null || payload.Length < 1 || payload.Length > PacketGuardAndRateLimiter.MaxCommandBytes)
                throw new ArgumentException("Invalid RPC command size.");
            Payload = (byte[])payload.Clone();
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsReader)
            {
                var reader = serializer.GetFastBufferReader();
                Payload = Array.Empty<byte>();
                if (!reader.TryBeginRead(sizeof(ushort)))
                    return;
                reader.ReadValueSafe(out ushort count);
                if (count == 0 || count > PacketGuardAndRateLimiter.MaxCommandBytes || !reader.TryBeginRead(count))
                {
                    reader.Seek(reader.Length);
                    return;
                }
                byte[] bytes = new byte[count];
                reader.ReadBytesSafe(ref bytes, count);
                Payload = bytes;
            }
            else
            {
                if (Payload == null || Payload.Length == 0 || Payload.Length > PacketGuardAndRateLimiter.MaxCommandBytes)
                    throw new InvalidDataException("Invalid command payload.");
                var writer = serializer.GetFastBufferWriter();
                writer.WriteValueSafe((ushort)Payload.Length);
                writer.WriteBytesSafe(Payload);
            }
        }
    }

    /// <summary>Versioned bounded binary DTOs. Recipient slots refer to the server's ordered lobby seats.</summary>
    public static partial class MatchWireCodec
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static byte[] WriteCommand(MatchCommand command, uint sequence, IReadOnlyList<PlayerId> seats)
        {
            if (command == null || sequence == 0 || !Enum.IsDefined(typeof(MatchCommandKind), command.Kind) ||
                command.Text.Length > PacketGuardAndRateLimiter.MaxChatCharacters)
                throw new ArgumentException("Invalid command fields.");
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Utf8, true);
            writer.Write((byte)1);
            writer.Write(sequence);
            writer.Write((byte)command.Kind);
            WriteCardId(writer, command.Card.Value);
            WriteCardId(writer, command.OtherCard.Value);
            WriteSeat(writer, command.Target, seats);
            writer.Write(command.Value);
            writer.Write(command.Seed);
            WriteText(writer, command.Text);
            if (command.Cards.Count > ushort.MaxValue)
                throw new ArgumentException("Too many card selections.");
            writer.Write((ushort)command.Cards.Count);
            foreach (MatchCardSelection selection in command.Cards)
            {
                if (selection.Card.Value == 0)
                    throw new ArgumentException("A selected card needs a physical identifier.");
                WriteCardId(writer, selection.Card.Value);
                WriteSeat(writer, selection.Recipient, seats);
            }
            writer.Flush();
            if (stream.Length > PacketGuardAndRateLimiter.MaxCommandBytes)
                throw new ArgumentException("Command exceeds the RPC limit.");
            return stream.ToArray();
        }

        public static bool TryReadCommand(byte[] bytes, IReadOnlyList<PlayerId> seats, out MatchCommand command,
            out uint sequence)
        {
            command = null;
            sequence = 0;
            if (bytes == null || bytes.Length < 27 || bytes.Length > PacketGuardAndRateLimiter.MaxCommandBytes)
                return false;
            try
            {
                using var stream = new MemoryStream(bytes, false);
                using var reader = new BinaryReader(stream, Utf8);
                if (reader.ReadByte() != 1)
                    return false;
                sequence = reader.ReadUInt32();
                var kind = (MatchCommandKind)reader.ReadByte();
                if (sequence == 0 || !Enum.IsDefined(typeof(MatchCommandKind), kind))
                    return false;
                var card = new CardInstanceId(reader.ReadUInt16());
                var other = new CardInstanceId(reader.ReadUInt16());
                PlayerId? target = ReadSeat(reader, seats);
                int value = reader.ReadInt32();
                ulong seed = reader.ReadUInt64();
                string text = ReadText(reader, 720);
                if (text.Length > PacketGuardAndRateLimiter.MaxChatCharacters)
                    return false;
                int count = reader.ReadUInt16();
                if (count > (stream.Length - stream.Position) / 3)
                    return false;
                var selections = new MatchCardSelection[count];
                for (int i = 0; i < count; i++)
                {
                    var selected = new CardInstanceId(reader.ReadUInt16());
                    if (selected.Value == 0)
                        return false;
                    selections[i] = new MatchCardSelection(selected, ReadSeat(reader, seats));
                }
                if (stream.Position != stream.Length)
                    return false;
                command = new MatchCommand(kind, card, other, target, value, seed, text, selections);
                return true;
            }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
            catch (ArgumentException) { return false; }
        }

        public static byte[] WriteState(ClientMatchState state)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Utf8, true);
            var seats = state.Seats.Select(seat => seat.Id).ToArray();
            if (seats.Length < 1 || seats.Length > 6 || seats.Distinct().Count() != seats.Length)
                throw new ArgumentException("Invalid client seat list.");
            writer.Write((byte)7);
            writer.Write(state.View.Viewer.Value);
            writer.Write((byte)seats.Length);
            foreach (ClientSeatState seat in state.Seats)
            {
                writer.Write(seat.Id.Value);
                WriteText(writer, seat.Name);
                writer.Write(seat.IsBot);
                writer.Write((byte)seat.Gender);
                writer.Write(seat.Ready);
                writer.Write((byte)seat.Level);
                writer.Write(seat.GearBonus);
                writer.Write(seat.Dead);
                writer.Write((byte)seat.Control);
                writer.Write((byte)seat.Avatar);
                writer.Write((ushort)seat.ActiveCurses);
                writer.Write(seat.HalflingSaleAvailable);
                writer.Write(seat.HasTakeoverVote);
                writer.Write(state.View.HandCounts.TryGetValue(seat.Id, out int count) ? count : 0);
                writer.Write((ushort)(state.View.HandDoorCounts.TryGetValue(seat.Id, out int dCount) ? dCount : 0));
                writer.Write((ushort)(state.View.HandTreasureCounts.TryGetValue(seat.Id, out int tCount) ? tCount : 0));
            }
            writer.Write((byte)state.Phase);
            WriteSeat(writer, state.ActivePlayer, seats);
            writer.Write(state.TurnNumber);
            writer.Write((int)state.ReactionRemaining);
            writer.Write((int)state.EscapeRemaining);
            writer.Write((ushort)state.CharityExcess);
            WriteCards(writer, state.View.Cards, seats);
            WriteCards(writer, state.View.PrivateDoorPeek, seats);
            WriteCombatAndPiles(writer, state, seats);
            writer.Write(state.PendingTrade != null);
            if (state.PendingTrade != null)
            {
                WriteSeat(writer, state.PendingTrade.From, seats);
                WriteSeat(writer, state.PendingTrade.To, seats);
                WriteCardId(writer, state.PendingTrade.OfferedCard.Value);
                WriteCardId(writer, state.PendingTrade.RequestedCard.Value);
            }
            WriteLiveTrade(writer, state, seats);
            WriteRuleChoices(writer, state, seats);
            writer.Flush();
            if (stream.Length > PacketGuardAndRateLimiter.MaxPacketBytes)
                throw new ArgumentException("Client resync exceeds the packet limit.");
            return stream.ToArray();
        }

        public static bool TryReadState(byte[] bytes, out ClientMatchState state)
        {
            state = null;
            if (bytes == null || bytes.Length < 6 || bytes.Length > PacketGuardAndRateLimiter.MaxPacketBytes)
                return false;
            try
            {
                using var stream = new MemoryStream(bytes, false);
                using var reader = new BinaryReader(stream, Utf8);
                if (reader.ReadByte() != 7)
                    return false;
                var viewer = new PlayerId(reader.ReadInt32());
                int count = reader.ReadByte();
                if (count < 1 || count > 6)
                    return false;
                var seats = new ClientSeatState[count];
                var ids = new PlayerId[count];
                var handCounts = new Dictionary<PlayerId, int>();
                var doorCounts = new Dictionary<PlayerId, int>();
                var treasureCounts = new Dictionary<PlayerId, int>();
                for (int i = 0; i < count; i++)
                {
                    ids[i] = new PlayerId(reader.ReadInt32());
                    string name = ReadText(reader, 1024);
                    bool bot = reader.ReadBoolean();
                    int gender = reader.ReadByte();
                    bool ready = reader.ReadBoolean();
                    int level = reader.ReadByte();
                    int bonus = reader.ReadInt32();
                    bool dead = reader.ReadBoolean();
                    int control = reader.ReadByte();
                    int avatar = reader.ReadByte();
                    var activeCurses = (ActiveCurseFlags)reader.ReadUInt16();
                    bool halflingSaleAvailable = reader.ReadBoolean();
                    bool hasTakeoverVote = reader.ReadBoolean();
                    int handCount = reader.ReadInt32();
                    int doorCount = reader.ReadUInt16();
                    int treasureCount = reader.ReadUInt16();
                    if (avatar >= ClientSeatState.AvatarCount || gender > 2 || level < 1 || level > 10 || control > 3 || handCount < 0 || handCount > ushort.MaxValue ||
                        doorCount > handCount || treasureCount > handCount || doorCount + treasureCount > handCount ||
                        handCounts.ContainsKey(ids[i]))
                        return false;
                    seats[i] = new ClientSeatState(ids[i], name, bot, gender, ready, level, bonus, dead, control, avatar, activeCurses, halflingSaleAvailable, hasTakeoverVote);
                    handCounts.Add(ids[i], handCount);
                    doorCounts.Add(ids[i], doorCount);
                    treasureCounts.Add(ids[i], treasureCount);
                }
                if (!handCounts.ContainsKey(viewer))
                    return false;
                var phase = (TurnPhase)reader.ReadByte();
                PlayerId? active = ReadSeat(reader, ids);
                int turn = reader.ReadInt32();
                int reaction = reader.ReadInt32();
                int escape = reader.ReadInt32();
                if (!Enum.IsDefined(typeof(TurnPhase), phase) || turn < 0 || reaction < 0 || reaction > 20000 || escape < 0 || escape > 10000)
                    return false;
                int excess = reader.ReadUInt16();
                if (excess > handCounts[viewer] || (excess > 0 && (phase != TurnPhase.Charity || active != viewer)))
                    return false;
                var cards = ReadCards(reader, ids);
                var peek = ReadCards(reader, ids);
                ReadCombatAndPiles(reader, ids, out CombatState combat, out PublicPileState[] piles, out string notice);
                CardMovementState[] movements = ReadMovements(reader, ids, viewer);
                PendingTradeOffer pendingTrade = null;
                if (reader.ReadBoolean())
                {
                    PlayerId? tFrom = ReadSeat(reader, ids);
                    PlayerId? tTo = ReadSeat(reader, ids);
                    var tOffered = new CardInstanceId(reader.ReadUInt16());
                    var tRequested = new CardInstanceId(reader.ReadUInt16());
                    if (!tFrom.HasValue || !tTo.HasValue)
                        return false;
                    pendingTrade = new PendingTradeOffer(tFrom.Value, tTo.Value, tOffered, tRequested);
                }
                ReadLiveTrade(reader, ids, viewer, out var tradeSession, out var tradeDeliveries);
                ReadRuleChoices(reader, ids, out var pendingTreasureDraw, out var pendingOrcCurse,
                    out var deathLootPicker, out var deathLootVictim, out var pendingExtraSplit, out var pendingThiefRoll,
                    out var pendingGenerosity);
                if (stream.Position != stream.Length || cards.Any(card => card.Zone == CardZone.InDeck ||
                    (card.Zone == CardZone.InHand && card.OwnerId != viewer)) || peek.Count > 3)
                    return false;
                state = new ClientMatchState(new ClientViewState(viewer, cards, handCounts, peek, doorCounts, treasureCounts), seats, phase, active,
                    turn, reaction, escape, excess, combat, piles, notice, movements, pendingTrade, tradeSession, tradeDeliveries,
                    pendingTreasureDraw, pendingOrcCurse, deathLootPicker, deathLootVictim, pendingExtraSplit, pendingThiefRoll,
                    pendingGenerosity);
                return true;
            }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private static void WriteCards(BinaryWriter writer, IReadOnlyList<VisibleCard> cards, IReadOnlyList<PlayerId> seats)
        {
            if (cards.Count > ushort.MaxValue)
                throw new ArgumentException("Too many visible cards.");
            writer.Write((ushort)cards.Count);
            foreach (VisibleCard card in cards)
            {
                WriteCardId(writer, card.Id.Value);
                WriteText(writer, card.CardId ?? string.Empty);
                WriteSeat(writer, card.OwnerId, seats);
                writer.Write((byte)card.Zone);
                writer.Write((byte)card.DeckType);
                writer.Write((byte)((card.Cursed ? 1 : 0) | (card.Cheated ? 2 : 0) | (card.HirelingCarried ? 4 : 0)));
                WriteCardId(writer, card.AttachedToCardId.HasValue ? card.AttachedToCardId.Value.Value : 0);
            }
        }

        private static IReadOnlyList<VisibleCard> ReadCards(BinaryReader reader, IReadOnlyList<PlayerId> seats)
        {
            int count = reader.ReadUInt16();
            if (count > (reader.BaseStream.Length - reader.BaseStream.Position) / 9)
                throw new InvalidDataException("Invalid visible card count.");
            var cards = new VisibleCard[count];
            var seen = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int id = reader.ReadUInt16();
                string definition = ReadText(reader, 1024);
                PlayerId? owner = ReadSeat(reader, seats);
                var zone = (CardZone)reader.ReadByte();
                var deck = (CardDeckType)reader.ReadByte();
                byte flags = reader.ReadByte();
                int attachedTo = reader.ReadUInt16();
                if (id == 0 || flags > 7 || !seen.Add(id) || !Enum.IsDefined(typeof(CardZone), zone) ||
                    !Enum.IsDefined(typeof(CardDeckType), deck))
                    throw new InvalidDataException("Invalid visible card.");
                cards[i] = new VisibleCard(new CardInstanceId(id), definition, owner, zone, deck,
                    (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0,
                    attachedTo == 0 ? (CardInstanceId?)null : new CardInstanceId(attachedTo));
            }
            return Array.AsReadOnly(cards);
        }

        private static void WriteCardId(BinaryWriter writer, int id)
        {
            if (id < 0 || id > ushort.MaxValue)
                throw new ArgumentException("Card identifier exceeds its wire range.");
            writer.Write((ushort)id);
        }

        private static void WriteSeat(BinaryWriter writer, PlayerId? seat, IReadOnlyList<PlayerId> seats)
        {
            if (!seat.HasValue)
            {
                writer.Write(byte.MaxValue);
                return;
            }
            for (int i = 0; i < seats.Count; i++)
            {
                if (seats[i] == seat.Value)
                {
                    writer.Write((byte)i);
                    return;
                }
            }
            throw new ArgumentException("Unknown target seat.");
        }

        private static PlayerId? ReadSeat(BinaryReader reader, IReadOnlyList<PlayerId> seats)
        {
            int slot = reader.ReadByte();
            if (slot == byte.MaxValue)
                return null;
            if (slot >= seats.Count)
                throw new InvalidDataException("Unknown target seat slot.");
            return seats[slot];
        }

        private static void WriteText(BinaryWriter writer, string text)
        {
            byte[] bytes = Utf8.GetBytes(text ?? string.Empty);
            if (bytes.Length > 1024)
                throw new ArgumentException("Text exceeds its wire limit.");
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }

        private static string ReadText(BinaryReader reader, int limit)
        {
            int length = reader.ReadUInt16();
            if (length > limit || length > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("Invalid text length.");
            return Utf8.GetString(reader.ReadBytes(length));
        }
    }
}
