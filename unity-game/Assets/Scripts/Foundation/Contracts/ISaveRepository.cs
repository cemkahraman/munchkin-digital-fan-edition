using System;
using System.Collections.Generic;

namespace Munchkin.Foundation.Contracts
{
    public interface ISaveRepository
    {
        void CommitAtomic(string matchHexId, int turnNumber, ReadOnlySpan<byte> envelopeBytes);
        IReadOnlyList<SaveHeaderMetadata> ListMatchesAndTurns();
        byte[] ReadEnvelope(string matchHexId, int turnNumber);
        void CleanupOrphanedTempFiles();
    }
}
