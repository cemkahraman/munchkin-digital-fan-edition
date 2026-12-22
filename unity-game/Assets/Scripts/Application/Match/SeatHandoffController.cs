using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public enum SeatControl { ConnectedHuman, ReconnectWait, TempBotControlled, PermanentBot }

    /// <summary>Owns authentication and the atomic boundary between a bot action and a returning human.</summary>
    public sealed class SeatHandoffController
    {
        private sealed class Seat
        {
            public byte[] Token;
            public SeatControl Control;
            public bool Thinking;
            public bool Committed;
            public bool Returning;
        }

        private readonly Dictionary<PlayerId, Seat> _seats = new Dictionary<PlayerId, Seat>();
        public event Action<PlayerId> HumanReturned;

        public SeatHandoffController(IReadOnlyList<LobbySeat> seats)
        {
            using var rng = RandomNumberGenerator.Create();
            foreach (LobbySeat seat in seats)
            {
                var token = new byte[16];
                rng.GetBytes(token);
                _seats.Add(seat.Id, new Seat { Token = token,
                    Control = seat.IsBot ? SeatControl.PermanentBot : SeatControl.ConnectedHuman });
            }
        }

        public SeatControl GetControl(PlayerId seat) => _seats[seat].Control;
        public byte[] GetToken(PlayerId seat) => (byte[])_seats[seat].Token.Clone();
        public bool IsThinking(PlayerId seat) => _seats[seat].Thinking;
        public bool IsActionCommitted(PlayerId seat) => _seats[seat].Committed;
        public bool IsReturnPending(PlayerId seat) => _seats[seat].Returning;

        public bool Disconnect(PlayerId seat)
        {
            if (!_seats.TryGetValue(seat, out Seat state) || state.Control != SeatControl.ConnectedHuman)
                return false;
            state.Control = SeatControl.ReconnectWait;
            return true;
        }

        public bool GiveToBot(PlayerId seat)
        {
            if (!_seats.TryGetValue(seat, out Seat state) ||
                state.Control is SeatControl.PermanentBot or SeatControl.TempBotControlled || state.Committed)
                return false;
            state.Control = SeatControl.TempBotControlled;
            return true;
        }

        public bool TryReturn(PlayerId seat, ReadOnlySpan<byte> token)
        {
            if (!_seats.TryGetValue(seat, out Seat state) || state.Control == SeatControl.PermanentBot ||
                token.Length != 16 || !SameToken(state.Token, token))
                return false;
            if (state.Control == SeatControl.ConnectedHuman)
                return true;
            state.Thinking = false;
            if (state.Committed)
                state.Returning = true;
            else
                Return(seat, state);
            return true;
        }

        public bool BeginThinking(PlayerId seat)
        {
            if (!_seats.TryGetValue(seat, out Seat state) || state.Returning || state.Committed ||
                state.Control is not (SeatControl.TempBotControlled or SeatControl.PermanentBot))
                return false;
            state.Thinking = true;
            return true;
        }

        public bool CommitBotAction(PlayerId seat)
        {
            if (!_seats.TryGetValue(seat, out Seat state) || !state.Thinking || state.Committed)
                return false;
            state.Thinking = false;
            state.Committed = true;
            return true;
        }

        public bool CompleteBotAction(PlayerId seat)
        {
            if (!_seats.TryGetValue(seat, out Seat state) || !state.Committed)
                return false;
            state.Committed = false;
            if (state.Returning)
                Return(seat, state);
            return true;
        }

        public void CancelThinking()
        {
            foreach (Seat seat in _seats.Values)
                seat.Thinking = false;
        }

        private void Return(PlayerId id, Seat seat)
        {
            seat.Returning = false;
            seat.Control = SeatControl.ConnectedHuman;
            HumanReturned?.Invoke(id);
        }

        private static bool SameToken(byte[] expected, ReadOnlySpan<byte> actual)
        {
            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
                difference |= expected[i] ^ actual[i];
            return difference == 0;
        }
    }
}
