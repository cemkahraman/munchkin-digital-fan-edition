using System;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>Server calendar for date-based card conditions.</summary>
    public interface IServerClock
    {
        DateTime UtcNow { get; }
    }

    /// <summary>Monotonic time source for elapsed game timers.</summary>
    public interface IMonotonicClock
    {
        long CurrentTicks { get; }
        double ElapsedMillisecondsSince(long startTicks);
    }
}
