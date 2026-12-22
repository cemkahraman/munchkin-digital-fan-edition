using System;

namespace Munchkin.Foundation.Contracts
{
    public readonly struct SaveHeaderMetadata
    {
        public SaveHeaderMetadata(ushort formatVersion, Guid matchId, int turnNumber, long savedUtcUnixSeconds)
        {
            FormatVersion = formatVersion;
            MatchId = matchId;
            TurnNumber = turnNumber;
            SavedUtcUnixSeconds = savedUtcUnixSeconds;
        }
        public ushort FormatVersion { get; }
        public Guid MatchId { get; }
        public int TurnNumber { get; }
        public long SavedUtcUnixSeconds { get; }
    }

    public interface ISaveSnapshotCodec
    {
        byte[] Seal(in MatchSnapshot snapshot, long savedUtcUnixSeconds);
        bool TryVerifyHeader(ReadOnlySpan<byte> envelope, out SaveHeaderMetadata header);
        MatchSnapshot Unseal(ReadOnlySpan<byte> envelope);
    }
}
