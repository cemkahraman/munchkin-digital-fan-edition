using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Reads the server's UTC calendar.</summary>
    public sealed class ServerClock : IServerClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
