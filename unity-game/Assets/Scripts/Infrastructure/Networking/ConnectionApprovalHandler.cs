using System;
using System.Buffers.Binary;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Infrastructure.Networking
{
    public sealed class ConnectionApprovalHandler
    {
        public const ushort ProtocolVersion = 8;
        public const int PayloadBytes = 50;
        private readonly byte[] _catalogHash;
        private readonly SeatRegistry _seats;
        private readonly Func<bool> _inMatch;
        private readonly ulong _serverClient;

        public ConnectionApprovalHandler(byte[] catalogHash, SeatRegistry seats, Func<bool> inMatch, ulong serverClient = 0)
        {
            if (catalogHash == null || catalogHash.Length != 32)
                throw new ArgumentException("Expected a 32-byte catalog digest.", nameof(catalogHash));
            _catalogHash = (byte[])catalogHash.Clone();
            _seats = seats ?? throw new ArgumentNullException(nameof(seats));
            _inMatch = inMatch ?? throw new ArgumentNullException(nameof(inMatch));
            _serverClient = serverClient;
        }

        public static byte[] CreatePayload(byte[] hash, byte[] token)
        {
            if (hash == null || hash.Length != 32 || token == null || token.Length != 16)
                throw new ArgumentException("Invalid connection payload fields.");
            var payload = new byte[PayloadBytes];
            BinaryPrimitives.WriteUInt16LittleEndian(payload, ProtocolVersion);
            hash.CopyTo(payload, 2);
            token.CopyTo(payload, 34);
            return payload;
        }

        public string Approve(ulong client, ReadOnlySpan<byte> payload, out PlayerId seat, out ulong? replaced)
        {
            seat = default;
            replaced = null;
            if (client == _serverClient)
            {
                seat = _seats.Host;
                return _seats.TryBind(client, seat, out replaced) ? string.Empty : "ERR_SEAT_TOKEN";
            }
            if (payload.Length > 128 || payload.Length != PayloadBytes)
                return "ERR_PAYLOAD";
            if (BinaryPrimitives.ReadUInt16LittleEndian(payload) != ProtocolVersion)
                return "ERR_VERSION";
            int difference = 0;
            for (int i = 0; i < 32; i++)
                difference |= payload[i + 2] ^ _catalogHash[i];
            if (difference != 0)
                return "ERR_CATALOG";
            var token = payload.Slice(34, 16);
            bool known = _seats.TryResolveToken(token, out seat);
            if (_seats.TryResolveClient(client, out PlayerId current) && (!known || current != seat))
                return "ERR_SEAT_TOKEN";
            if (known && _seats.IsBotSeat(seat))
                return "ERR_SEAT_TOKEN";
            if (!known)
            {
                if (_inMatch())
                    return "ERR_SEAT_TOKEN";
                if (!_seats.TryAllocate(token, out seat))
                    return _seats.SeatCount >= 6 ? "ERR_FULL" : "ERR_SEAT_TOKEN";
            }
            return _seats.TryBind(client, seat, out replaced) ? string.Empty : "ERR_SEAT_TOKEN";
        }
    }
}
