using System;
using System.Collections.Generic;
using System.IO;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Infrastructure.Networking
{
    public static partial class MatchWireCodec
    {
        private static void WriteCombatAndPiles(BinaryWriter writer, ClientMatchState state, IReadOnlyList<PlayerId> seats)
        {
            CombatState combat = state.Combat;
            writer.Write(combat != null);
            if (combat != null)
            {
                writer.Write(combat.EncounterId);
                WriteSeat(writer, combat.Owner, seats);
                WriteCardId(writer, combat.Monster.Value);
                writer.Write((byte)combat.Stage);
                writer.Write(combat.PlayerPower);
                writer.Write(combat.MonsterPower);
                writer.Write(combat.WinsTies);
                writer.Write(combat.EscapeModifier);
                writer.Write((byte)combat.Die);
                writer.Write(combat.Levels);
                writer.Write(combat.Treasures);
                WriteText(writer, combat.Notice);
                WriteSeat(writer, combat.Helper, seats);
                writer.Write(combat.HelperTreasureShare);
                WriteSeat(writer, combat.PendingHelper, seats);
                writer.Write(combat.PendingTreasureOffer);
                writer.Write(combat.VictoryPassedMask);
                writer.Write(combat.HelpRequested);
                if (combat.HelpOffers.Count > 6) throw new InvalidDataException("Too many help offers.");
                writer.Write((byte)combat.HelpOffers.Count);
                foreach (CombatHelpOffer offer in combat.HelpOffers)
                {
                    WriteSeat(writer, offer.Bidder, seats);
                    writer.Write(offer.RequestedTreasures);
                }
                WriteSeat(writer, combat.EscapingPlayer, seats);
                WriteCardId(writer, combat.EscapeMonster.Value);
                writer.Write(combat.EscapeIndex); writer.Write(combat.EscapeCount);
                WriteText(writer, combat.EscapeMonsterTitle);
                writer.Write(combat.EscapeRollSucceeded);
                if (combat.EscapeRolls.Count > 12) throw new InvalidDataException("Too many escape rolls.");
                writer.Write((ushort)combat.EscapeRolls.Count);
                foreach (CombatEscapeRoll roll in combat.EscapeRolls)
                {
                    WriteSeat(writer, roll.Player, seats); WriteCardId(writer, roll.Monster.Value);
                    WriteText(writer, roll.Title); writer.Write((byte)roll.Die);
                    writer.Write(roll.Modifier); writer.Write(roll.Escaped);
                }
            }
            writer.Write((byte)state.Piles.Count);
            foreach (PublicPileState pile in state.Piles)
            {
                writer.Write((byte)pile.Kind);
                writer.Write(pile.Remaining);
                writer.Write(pile.Discarded);
                writer.Write(pile.Shuffle);
                WriteCards(writer, pile.TopDiscard.HasValue ? new[] { pile.TopDiscard.Value } : Array.Empty<VisibleCard>(), seats);
            }
            WriteText(writer, state.Notice);
            if (state.Movements.Count > 64) throw new InvalidDataException("Too many recent card movements.");
            writer.Write((byte)state.Movements.Count);
            foreach (CardMovementState move in state.Movements)
            {
                writer.Write(move.Sequence);
                writer.Write((byte)move.Kind);
                writer.Write((byte)move.From);
                writer.Write((byte)move.To);
                WriteSeat(writer, move.PreviousOwner, seats);
                WriteSeat(writer, move.NewOwner, seats);
                WriteCards(writer, move.Face.HasValue ? new[] { move.Face.Value } : Array.Empty<VisibleCard>(), seats);
            }
        }

        private static CardMovementState[] ReadMovements(BinaryReader reader, IReadOnlyList<PlayerId> seats, PlayerId viewer)
        {
            int count = reader.ReadByte();
            if (count > 64) throw new InvalidDataException("Invalid card movement count.");
            var moves = new CardMovementState[count];
            long previous = 0;
            for (int index = 0; index < count; index++)
            {
                long sequence = reader.ReadInt64();
                var kind = (CardDeckType)reader.ReadByte();
                var from = (CardZone)reader.ReadByte();
                var to = (CardZone)reader.ReadByte();
                PlayerId? previousOwner = ReadSeat(reader, seats);
                PlayerId? newOwner = ReadSeat(reader, seats);
                var faces = ReadCards(reader, seats);
                if (sequence <= previous || !Enum.IsDefined(typeof(CardDeckType), kind) ||
                    !Enum.IsDefined(typeof(CardZone), from) || !Enum.IsDefined(typeof(CardZone), to) || faces.Count > 1 ||
                    (faces.Count > 0 && (to == CardZone.InDeck || (to == CardZone.InHand && newOwner != viewer) ||
                        faces[0].Zone == CardZone.InDeck || (faces[0].Zone == CardZone.InHand && faces[0].OwnerId != viewer))))
                    throw new InvalidDataException("Invalid or private card movement.");
                moves[index] = new CardMovementState(sequence, kind, from, to, previousOwner, newOwner,
                    faces.Count == 0 ? (VisibleCard?)null : faces[0]);
                previous = sequence;
            }
            return moves;
        }

        private static void ReadCombatAndPiles(BinaryReader reader, IReadOnlyList<PlayerId> seats,
            out CombatState combat, out PublicPileState[] piles, out string notice)
        {
            combat = null;
            if (reader.ReadBoolean())
            {
                int encounter = reader.ReadInt32();
                PlayerId? owner = ReadSeat(reader, seats);
                int monster = reader.ReadUInt16();
                var stage = (CombatStage)reader.ReadByte();
                int playerPower = reader.ReadInt32();
                int monsterPower = reader.ReadInt32();
                bool ties = reader.ReadBoolean();
                int modifier = reader.ReadInt32();
                int die = reader.ReadByte();
                int levels = reader.ReadInt32();
                int treasures = reader.ReadInt32();
                string message = ReadText(reader, 1024);
                PlayerId? helper = ReadSeat(reader, seats);
                int helperShare = reader.ReadInt32();
                PlayerId? pendingHelper = ReadSeat(reader, seats);
                int pendingOffer = reader.ReadInt32();
                int victoryPassedMask = reader.ReadInt32();
                bool helpRequested = reader.ReadBoolean();
                int offerCount = reader.ReadByte();
                if (offerCount > 6) throw new InvalidDataException("Invalid help offer count.");
                var offers = new CombatHelpOffer[offerCount];
                for (int i = 0; i < offerCount; i++)
                {
                    PlayerId? bidder = ReadSeat(reader, seats);
                    int req = reader.ReadInt32();
                    if (!bidder.HasValue || req < 0 || req > 276)
                        throw new InvalidDataException("Invalid help offer.");
                    offers[i] = new CombatHelpOffer(bidder.Value, req);
                }
                PlayerId? escapingPlayer = ReadSeat(reader, seats);
                var escapeMonster = new CardInstanceId(reader.ReadUInt16());
                int escapeIndex = reader.ReadInt32(); int escapeCount = reader.ReadInt32();
                string escapeTitle = ReadText(reader, 256);
                bool escapeRollSucceeded = reader.ReadBoolean();
                int rollCount = reader.ReadUInt16();
                if (escapeCount < 0 || escapeCount > 552 || escapeIndex < 0 || escapeIndex > escapeCount ||
                    rollCount > escapeCount || rollCount > 12 ||
                    (escapingPlayer.HasValue && (escapingPlayer != owner && escapingPlayer != helper)) ||
                    (escapingPlayer.HasValue && (escapeMonster.Value == 0 || escapeIndex >= escapeCount)))
                    throw new InvalidDataException("Invalid escape session.");
                var escapeRolls = new CombatEscapeRoll[rollCount];
                for (int i = 0; i < rollCount; i++)
                {
                    PlayerId? player = ReadSeat(reader, seats);
                    var source = new CardInstanceId(reader.ReadUInt16());
                    string title = ReadText(reader, 256); int face = reader.ReadByte();
                    int rollModifier = reader.ReadInt32(); bool escaped = reader.ReadBoolean();
                    if (!player.HasValue || (player != owner && player != helper) || source.Value == 0 || face < 1 || face > 6)
                        throw new InvalidDataException("Invalid escape roll.");
                    escapeRolls[i] = new CombatEscapeRoll(player.Value, source, title, face, rollModifier, escaped);
                }
                if (encounter < 1 || !owner.HasValue || monster == 0 || !Enum.IsDefined(typeof(CombatStage), stage) ||
                    monsterPower < 1 || die > 6 || levels < 0 || treasures < 0 || levels > 100 || treasures > 276 ||
                    helperShare < 0 || helperShare > 276 || pendingOffer < 0 || pendingOffer > 276)
                    throw new InvalidDataException("Invalid public combat.");
                combat = new CombatState(encounter, owner.Value, new CardInstanceId(monster), stage,
                    playerPower, monsterPower, ties, modifier, die, levels, treasures, message,
                    helper, helperShare, pendingHelper, pendingOffer, victoryPassedMask, helpRequested, offers,
                    escapingPlayer, escapeMonster, escapeIndex, escapeCount, escapeTitle, escapeRolls, escapeRollSucceeded);
            }
            int count = reader.ReadByte();
            if (count != 0 && count != 2)
                throw new InvalidDataException("Invalid pile count.");
            piles = new PublicPileState[count];
            var kinds = new HashSet<CardDeckType>();
            for (int index = 0; index < count; index++)
            {
                var kind = (CardDeckType)reader.ReadByte();
                int remaining = reader.ReadInt32();
                int discarded = reader.ReadInt32();
                int shuffle = reader.ReadInt32();
                var top = ReadCards(reader, seats);
                if (!Enum.IsDefined(typeof(CardDeckType), kind) || !kinds.Add(kind) || remaining < 0 || discarded < 0 ||
                    remaining > 276 || discarded > 276 || shuffle < 0 || top.Count > 1 ||
                    (discarded == 0) != (top.Count == 0) ||
                    (top.Count == 1 && (top[0].Zone != CardZone.InDiscard || top[0].DeckType != kind || top[0].OwnerId.HasValue)))
                    throw new InvalidDataException("Invalid public pile.");
                piles[index] = new PublicPileState(kind, remaining, discarded, top.Count == 0 ? (VisibleCard?)null : top[0], shuffle);
            }
            notice = ReadText(reader, 1024);
        }
    }
}
