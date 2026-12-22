using System;

namespace Munchkin.Foundation.Cards
{
    /// <summary>Deterministic PCG32 stream with an explicitly restorable 64-bit state.</summary>
    public sealed class SeededRng
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;
        private ulong _state;

        /// <summary>Initializes the stream from a seed.</summary>
        public SeededRng(ulong seed)
        {
            _state = unchecked(seed + Increment);
            NextUInt32();
        }

        /// <summary>Captures the state required to continue the stream.</summary>
        public ulong State => _state;

        /// <summary>Continues from a previously captured state.</summary>
        public void RestoreState(ulong state) => _state = state;

        /// <summary>Returns a uniformly distributed unsigned word.</summary>
        public uint NextUInt32()
        {
            ulong previous = _state;
            _state = unchecked(previous * Multiplier + Increment);
            uint value = unchecked((uint)(((previous >> 18) ^ previous) >> 27));
            int rotation = (int)(previous >> 59);
            return (value >> rotation) | (value << ((-rotation) & 31));
        }

        /// <summary>Returns a non-negative value below the exclusive bound without modulo bias.</summary>
        public int NextInt(int exclusiveUpperBound)
        {
            if (exclusiveUpperBound <= 0)
                throw new ArgumentOutOfRangeException(nameof(exclusiveUpperBound));

            uint bound = (uint)exclusiveUpperBound;
            uint threshold = unchecked(0U - bound) % bound;
            uint value;
            do
            {
                value = NextUInt32();
            } while (value < threshold);

            return (int)(value % bound);
        }
    }
}
