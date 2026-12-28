using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>An active Generosity curse: stage 1 picks opponent order, stage 2 gives an in-play item to each opponent in that order.</summary>
    public sealed class PendingGenerosityState
    {
        public PendingGenerosityState(PlayerId target, IEnumerable<PlayerId> remainingOpponents, int revision, bool orderConfirmed = false)
        {
            Target = target;
            RemainingOpponents = Array.AsReadOnly((remainingOpponents ?? Array.Empty<PlayerId>()).ToArray());
            Revision = revision;
            OrderConfirmed = orderConfirmed;
        }

        public PlayerId Target { get; }
        public IReadOnlyList<PlayerId> RemainingOpponents { get; }
        public int Revision { get; }
        public bool OrderConfirmed { get; }
    }
}
