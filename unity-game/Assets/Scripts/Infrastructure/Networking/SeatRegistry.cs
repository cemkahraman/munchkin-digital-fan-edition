using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Infrastructure.Networking
{
    /// <summary>Maps authenticated connection IDs to stable seats and keeps seat tokens private.</summary>
    public sealed class SeatRegistry
    {
        private readonly Dictionary<PlayerId, byte[]> _tokens = new Dictionary<PlayerId, byte[]>();
        private readonly Dictionary<ulong, PlayerId> _clients = new Dictionary<ulong, PlayerId>();
        private readonly Dictionary<PlayerId, ulong> _connections = new Dictionary<PlayerId, ulong>();
        private readonly HashSet<PlayerId> _bots = new HashSet<PlayerId>();

        public SeatRegistry(PlayerId host)
        {
            Host = host;
            RegisterSeat(host, NewToken());
        }

        public PlayerId Host { get; }
        public int SeatCount => _tokens.Count;
        public IReadOnlyList<PlayerId> Seats => Array.AsReadOnly(_tokens.Keys.OrderBy(id => id.Value).ToArray());
        public IReadOnlyList<(PlayerId Seat, ulong Client)> Connections =>
            Array.AsReadOnly(_connections.Select(pair => (pair.Key, pair.Value)).ToArray());

        public void RegisterSeat(PlayerId seat, ReadOnlySpan<byte> token, bool isBot = false)
        {
            if (_tokens.Count >= 6 || _tokens.ContainsKey(seat) || !ValidToken(token) || TryResolveToken(token, out _))
                throw new ArgumentException("Invalid or duplicate seat registration.");
            _tokens.Add(seat, token.ToArray());
            if (isBot)
                _bots.Add(seat);
        }

        public bool TryAllocate(ReadOnlySpan<byte> token, out PlayerId seat)
        {
            seat = default;
            if (_tokens.Count >= 6 || !ValidToken(token) || TryResolveToken(token, out _))
                return false;
            int value = 1;
            while (_tokens.ContainsKey(new PlayerId(value)))
                value++;
            seat = new PlayerId(value);
            RegisterSeat(seat, token);
            return true;
        }

        public byte[] GetToken(PlayerId seat) => (byte[])_tokens[seat].Clone();
        public bool ContainsSeat(PlayerId seat) => _tokens.ContainsKey(seat);
        public bool IsBotSeat(PlayerId seat) => _bots.Contains(seat);
        public bool TryResolveClient(ulong client, out PlayerId seat) => _clients.TryGetValue(client, out seat);
        public bool TryGetClient(PlayerId seat, out ulong client) => _connections.TryGetValue(seat, out client);

        public bool TryResolveToken(ReadOnlySpan<byte> token, out PlayerId seat)
        {
            seat = default;
            if (token.Length != 16)
                return false;
            foreach (var pair in _tokens)
            {
                int difference = 0;
                for (int i = 0; i < token.Length; i++)
                    difference |= token[i] ^ pair.Value[i];
                if (difference == 0)
                {
                    seat = pair.Key;
                    return true;
                }
            }
            return false;
        }

        public bool TryBind(ulong client, PlayerId seat, out ulong? replacedClient)
        {
            replacedClient = null;
            if (!_tokens.ContainsKey(seat) || (_clients.TryGetValue(client, out PlayerId existing) && existing != seat))
                return false;
            if (_connections.TryGetValue(seat, out ulong oldClient) && oldClient != client)
            {
                _clients.Remove(oldClient);
                replacedClient = oldClient;
            }
            _clients[client] = seat;
            _connections[seat] = client;
            return true;
        }

        public bool TryUnbind(ulong client, out PlayerId seat)
        {
            if (!_clients.TryGetValue(client, out seat))
                return false;
            _clients.Remove(client);
            _connections.Remove(seat);
            return true;
        }

        public bool RemoveLobbySeat(PlayerId seat)
        {
            if (seat == Host || _connections.ContainsKey(seat))
                return false;
            if (!_tokens.TryGetValue(seat, out byte[] token))
                return false;
            Array.Clear(token, 0, token.Length);
            return _tokens.Remove(seat);
        }

        public void RotateToken(PlayerId seat, ReadOnlySpan<byte> token)
        {
            if (!_tokens.ContainsKey(seat) || !ValidToken(token) ||
                (TryResolveToken(token, out PlayerId other) && other != seat))
                throw new ArgumentException("Invalid replacement token.");
            Array.Clear(_tokens[seat], 0, 16);
            _tokens[seat] = token.ToArray();
        }

        public static byte[] NewToken()
        {
            byte[] token = new byte[16];
            using var rng = RandomNumberGenerator.Create();
            do { rng.GetBytes(token); } while (!ValidToken(token));
            return token;
        }

        private static bool ValidToken(ReadOnlySpan<byte> token)
        {
            if (token.Length != 16)
                return false;
            byte combined = 0;
            foreach (byte value in token)
                combined |= value;
            return combined != 0;
        }
    }
}
