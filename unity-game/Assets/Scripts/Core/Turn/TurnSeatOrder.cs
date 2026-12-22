using System;

namespace Munchkin.Core.Turn
{
    /// <summary>Determines turn seats without privileging the organizer.</summary>
    public static class TurnSeatOrder
    {
        private const ulong TurnStream = 0x5455524eUL;

        /// <summary>Selects the first seat from the match seed's turn stream.</summary>
        public static int StartingSeat(ulong matchSeed, int playerCount)
        {
            ValidateCount(playerCount);
            if (matchSeed == 0)
                throw new ArgumentOutOfRangeException(nameof(matchSeed));

            // Same SplitMix64 finalizer used by the deck, with a separate TURN domain.
            ulong hash = unchecked(matchSeed + 0x9e3779b97f4a7c15UL * (TurnStream + 1));
            hash = unchecked((hash ^ (hash >> 30)) * 0xbf58476d1ce4e5b9UL);
            hash = unchecked((hash ^ (hash >> 27)) * 0x94d049bb133111ebUL);
            return (int)((hash ^ (hash >> 31)) % (ulong)playerCount);
        }

        /// <summary>Returns the clockwise successor, wrapping at the final seat.</summary>
        public static int NextSeat(int currentSeat, int playerCount)
        {
            ValidateCount(playerCount);
            if ((uint)currentSeat >= (uint)playerCount)
                throw new ArgumentOutOfRangeException(nameof(currentSeat));

            return (currentSeat + 1) % playerCount;
        }

        private static void ValidateCount(int count)
        {
            if (count < 3 || count > 6)
                throw new ArgumentOutOfRangeException(nameof(count), "A match has three to six seats.");
        }
    }
}
