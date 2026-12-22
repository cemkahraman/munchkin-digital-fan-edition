using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Infrastructure.Networking
{
    /// <summary>Applies bounded ingress, per-client cooldowns and a shared outgoing byte budget.</summary>
    public sealed class PacketGuardAndRateLimiter
    {
        public const int MaxRpcBytes = 1024;
        public const int RpcEnvelopeAllowance = 64;
        public const int MaxCommandBytes = MaxRpcBytes - RpcEnvelopeAllowance;
        public const int MaxPacketBytes = 32768;
        public const int MaxChatCharacters = 240;
        public const int OutgoingBytesPerSecond = 52500;
        private sealed class Client
        {
            public long Updated;
            public double Tokens = 20;
            public long? Chat;
            public long? Emote;
            public long? Log;
        }

        private readonly IMonotonicClock _clock;
        private readonly Dictionary<ulong, Client> _clients = new Dictionary<ulong, Client>();
        private long _outgoingUpdated;
        private double _outgoingTokens = OutgoingBytesPerSecond;
        public long ReservedWireBytes { get; private set; }

        public PacketGuardAndRateLimiter(IMonotonicClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _outgoingUpdated = clock.CurrentTicks;
        }

        public bool TryAcceptCommand(ulong client, int bytes)
        {
            if (bytes < 1 || bytes > MaxCommandBytes)
                return false;
            Client state = Get(client);
            state.Tokens = Math.Min(20, state.Tokens + Math.Max(0, _clock.ElapsedMillisecondsSince(state.Updated)) * 0.02);
            state.Updated = _clock.CurrentTicks;
            if (state.Tokens < 1)
                return false;
            state.Tokens--;
            return true;
        }

        public bool TryAcceptChat(ulong client, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxChatCharacters)
                return false;
            Client state = Get(client);
            if (state.Chat.HasValue && _clock.ElapsedMillisecondsSince(state.Chat.Value) < 1000)
                return false;
            state.Chat = _clock.CurrentTicks;
            return true;
        }

        public bool TryAcceptEmote(ulong client, int emote)
        {
            if (emote < 0 || emote > byte.MaxValue)
                return false;
            Client state = Get(client);
            if (state.Emote.HasValue && _clock.ElapsedMillisecondsSince(state.Emote.Value) < 2000)
                return false;
            state.Emote = _clock.CurrentTicks;
            return true;
        }

        public bool TryReserveOutgoing(int wireBytes)
        {
            if (wireBytes < 1 || wireBytes > OutgoingBytesPerSecond)
                return false;
            _outgoingTokens = Math.Min(OutgoingBytesPerSecond, _outgoingTokens +
                Math.Max(0, _clock.ElapsedMillisecondsSince(_outgoingUpdated)) * OutgoingBytesPerSecond / 1000);
            _outgoingUpdated = _clock.CurrentTicks;
            if (_outgoingTokens < wireBytes)
                return false;
            _outgoingTokens -= wireBytes;
            ReservedWireBytes += wireBytes;
            return true;
        }

        public bool TryLog(ulong client)
        {
            Client state = Get(client);
            if (state.Log.HasValue && _clock.ElapsedMillisecondsSince(state.Log.Value) < 1000)
                return false;
            state.Log = _clock.CurrentTicks;
            return true;
        }

        public void RemoveClient(ulong client) => _clients.Remove(client);

        private Client Get(ulong client)
        {
            if (!_clients.TryGetValue(client, out Client state))
            {
                state = new Client { Updated = _clock.CurrentTicks };
                _clients.Add(client, state);
            }
            return state;
        }
    }
}
