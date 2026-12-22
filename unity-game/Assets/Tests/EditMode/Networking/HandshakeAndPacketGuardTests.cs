using System;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;

namespace Munchkin.Tests.EditMode.Networking
{
    public sealed class HandshakeAndPacketGuardTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static byte[] Token(byte value) => Enumerable.Repeat(value, 16).ToArray();

        [TestCase(0, "ERR_VERSION")]
        [TestCase(2, "ERR_CATALOG")]
        [TestCase(49, "ERR_PAYLOAD")]
        [TestCase(129, "ERR_PAYLOAD")]
        public void HandshakeRejectsIncompatibleOrMalformedPayload(int mutation, string expected)
        {
            var approval = new ConnectionApprovalHandler(new byte[32], new SeatRegistry(Host), () => false);
            byte[] payload = ConnectionApprovalHandler.CreatePayload(new byte[32], Token(1));
            if (mutation == 49 || mutation == 129)
                Array.Resize(ref payload, mutation);
            else
                payload[mutation] ^= 1;
            Assert.That(approval.Approve(10, payload, out _, out _), Is.EqualTo(expected));
        }

        [Test]
        public void RebindInvalidatesOldConnectionAndRejectsUnknownTokenDuringMatch()
        {
            var seats = new SeatRegistry(Host);
            bool inMatch = false;
            var approval = new ConnectionApprovalHandler(new byte[32], seats, () => inMatch);
            byte[] payload = ConnectionApprovalHandler.CreatePayload(new byte[32], Token(2));
            Assert.That(approval.Approve(10, payload, out PlayerId seat, out _), Is.Empty);
            inMatch = true;
            Assert.That(approval.Approve(11, payload, out PlayerId rebound, out ulong? replaced), Is.Empty);
            Assert.That(rebound, Is.EqualTo(seat));
            Assert.That(replaced, Is.EqualTo(10UL));
            Assert.That(seats.TryResolveClient(10, out _), Is.False);
            Assert.That(approval.Approve(12, ConnectionApprovalHandler.CreatePayload(new byte[32], Token(3)),
                out _, out _), Is.EqualTo("ERR_SEAT_TOKEN"));
        }

        [Test]
        public void CapacityBotAndDuplicateClientAreEnforcedWithoutAllocatingExtraSeats()
        {
            var seats = new SeatRegistry(Host);
            seats.RegisterSeat(new PlayerId(2), Token(2), true);
            var approval = new ConnectionApprovalHandler(new byte[32], seats, () => false);
            Assert.That(approval.Approve(10, ConnectionApprovalHandler.CreatePayload(new byte[32], Token(2)),
                out _, out _), Is.EqualTo("ERR_SEAT_TOKEN"));
            Assert.That(approval.Approve(10, ConnectionApprovalHandler.CreatePayload(new byte[32], Token(3)),
                out _, out _), Is.Empty);
            Assert.That(approval.Approve(10, ConnectionApprovalHandler.CreatePayload(new byte[32], Token(4)),
                out _, out _), Is.EqualTo("ERR_SEAT_TOKEN"));
            Assert.That(seats.SeatCount, Is.EqualTo(3));
            for (byte i = 4; i <= 6; i++)
                Assert.That(approval.Approve(i + 10UL, ConnectionApprovalHandler.CreatePayload(new byte[32], Token(i)),
                    out _, out _), Is.Empty);
            Assert.That(approval.Approve(20, ConnectionApprovalHandler.CreatePayload(new byte[32], Token(7)),
                out _, out _), Is.EqualTo("ERR_FULL"));
        }

        [Test]
        public void TokenReadsAreCopiesAndZeroTokensCannotAllocate()
        {
            var seats = new SeatRegistry(Host);
            byte[] token = seats.GetToken(Host);
            byte original = token[0];
            token[0] ^= 1;
            Assert.That(seats.GetToken(Host)[0], Is.EqualTo(original));
            Assert.That(seats.TryAllocate(new byte[16], out _), Is.False);
        }

        [Test]
        public void RateBudgetRefillsAndKeepsClientsIndependent()
        {
            var clock = new Clock();
            var guard = new PacketGuardAndRateLimiter(clock);
            for (int i = 0; i < 20; i++)
                Assert.That(guard.TryAcceptCommand(1, 960), Is.True);
            Assert.That(guard.TryAcceptCommand(1, 1), Is.False);
            Assert.That(guard.TryAcceptCommand(2, 1), Is.True);
            Assert.That(guard.TryAcceptCommand(2, 961), Is.False);
            clock.CurrentTicks = 50;
            Assert.That(guard.TryAcceptCommand(1, 1), Is.True);
            Assert.That(guard.TryAcceptCommand(1, 1), Is.False);
        }

        [Test]
        public void ChatEmoteAndLogCooldownsUseMonotonicTime()
        {
            var clock = new Clock();
            var guard = new PacketGuardAndRateLimiter(clock);
            Assert.That(guard.TryAcceptChat(1, new string('a', 241)), Is.False);
            Assert.That(guard.TryAcceptChat(1, new string('a', 240)), Is.True);
            Assert.That(guard.TryAcceptChat(1, "again"), Is.False);
            Assert.That(guard.TryAcceptEmote(1, 256), Is.False);
            Assert.That(guard.TryAcceptEmote(1, 255), Is.True);
            Assert.That(guard.TryLog(1), Is.True);
            Assert.That(guard.TryLog(1), Is.False);
            clock.CurrentTicks = 1000;
            Assert.That(guard.TryAcceptChat(1, "again"), Is.True);
            Assert.That(guard.TryAcceptEmote(1, 0), Is.False);
            Assert.That(guard.TryLog(1), Is.True);
            clock.CurrentTicks = 2000;
            Assert.That(guard.TryAcceptEmote(1, 0), Is.True);
        }

        [Test]
        public void SharedOutgoingBudgetDefersUntilRefilled()
        {
            var clock = new Clock();
            var guard = new PacketGuardAndRateLimiter(clock);
            Assert.That(guard.TryReserveOutgoing(32768), Is.True);
            Assert.That(guard.TryReserveOutgoing(19732), Is.True);
            Assert.That(guard.TryReserveOutgoing(1), Is.False);
            clock.CurrentTicks = 1000;
            Assert.That(guard.TryReserveOutgoing(52500), Is.True);
            Assert.That(guard.ReservedWireBytes, Is.EqualTo(105000));
        }

        [Test]
        public void FullCharityFitsRpcAndEveryTruncationIsRejected()
        {
            var seats = new[] { Host, new PlayerId(2), new PlayerId(3) };
            var selections = Enumerable.Range(1, 276).Select(id =>
                new MatchCardSelection(new CardInstanceId(id), seats[1])).ToArray();
            var command = new MatchCommand(MatchCommandKind.Charity, cards: selections);
            byte[] bytes = MatchWireCodec.WriteCommand(command, 1, seats);
            Assert.That(bytes.Length, Is.LessThanOrEqualTo(960));
            Assert.That(MatchWireCodec.TryReadCommand(bytes, seats, out MatchCommand decoded, out uint sequence), Is.True);
            Assert.That(decoded.Cards.Count, Is.EqualTo(276));
            Assert.That(sequence, Is.EqualTo(1));
            for (int length = 0; length < bytes.Length; length++)
                Assert.That(MatchWireCodec.TryReadCommand(bytes.Take(length).ToArray(), seats, out _, out _), Is.False);
            Assert.That(MatchWireCodec.TryReadCommand(bytes.Concat(new byte[1]).ToArray(), seats, out _, out _), Is.False);
        }

        [Test]
        public void CommandsRejectUnknownKindsZeroSequenceAndOversizedBodies()
        {
            var seats = new[] { Host };
            byte[] bytes = MatchWireCodec.WriteCommand(new MatchCommand(MatchCommandKind.Chat, text: "Türkçe"), 1, seats);
            bytes[5] = 255;
            Assert.That(MatchWireCodec.TryReadCommand(bytes, seats, out _, out _), Is.False);
            bytes[5] = (byte)MatchCommandKind.Chat;
            bytes[1] = 0;
            Assert.That(MatchWireCodec.TryReadCommand(bytes, seats, out _, out _), Is.False);
            Assert.Throws<ArgumentException>(() => new BoundedCommandPacket(new byte[961]));
            Assert.That(MatchWireCodec.TryReadCommand(new byte[32769], seats, out _, out _), Is.False);
        }

        [TestCase(0, 0)]
        [TestCase(961, 0)]
        [TestCase(960, 3)]
        public void NetworkReaderRejectsInvalidLengthBeforeAllocatingBody(int declared, int available)
        {
            using var writer = new FastBufferWriter(2 + available, Allocator.Temp);
            writer.WriteValueSafe((ushort)declared);
            if (available > 0)
                writer.WriteBytesSafe(new byte[available]);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out BoundedCommandPacket packet);
            Assert.That(packet.Payload, Is.Empty);
        }

        [Test]
        public void NetworkReaderRoundTripsBoundedBody()
        {
            using var writer = new FastBufferWriter(962, Allocator.Temp);
            writer.WriteNetworkSerializable(new BoundedCommandPacket(new byte[960]));
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out BoundedCommandPacket packet);
            Assert.That(packet.Payload.Length, Is.EqualTo(960));
        }

        [TestCase(CardZone.InHand)]
        [TestCase(CardZone.InDeck)]
        public void StateDecoderRejectsHiddenOpponentCards(CardZone zone)
        {
            var other = new PlayerId(2);
            var view = new ClientViewState(Host, new[]
            {
                new VisibleCard(new CardInstanceId(1), "secret", other, zone, CardDeckType.Door)
            }, new Dictionary<PlayerId, int> { [Host] = 0, [other] = 1 }, Array.Empty<VisibleCard>());
            var state = new ClientMatchState(view, new[]
            {
                new ClientSeatState(Host, "Host", false, 0, true, 1, 0, false, 0),
                new ClientSeatState(other, "Other", false, 0, true, 1, 0, false, 0)
            }, TurnPhase.StartOfTurnPrep, Host, 1, 0, 0);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state), out _), Is.False);
        }

        private sealed class Clock : IMonotonicClock
        {
            public long CurrentTicks { get; set; }
            public double ElapsedMillisecondsSince(long startTicks) => CurrentTicks - startTicks;
        }
    }
}
