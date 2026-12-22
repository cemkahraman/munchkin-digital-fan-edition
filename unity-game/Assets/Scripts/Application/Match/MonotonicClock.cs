using System.Diagnostics;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Measures elapsed time independently of calendar changes.</summary>
    public sealed class MonotonicClock : IMonotonicClock
    {
        public long CurrentTicks => Stopwatch.GetTimestamp();

        public double ElapsedMillisecondsSince(long startTicks) =>
            (CurrentTicks - startTicks) * (1000d / Stopwatch.Frequency);
    }
}
