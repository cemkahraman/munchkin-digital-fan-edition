namespace Munchkin.Foundation.Contracts
{
    /// <summary>A recent server move. Hidden draws carry no physical or definition identifier.</summary>
    public sealed class CardMovementState
    {
        public CardMovementState(long sequence, CardDeckType kind, CardZone from, CardZone to,
            PlayerId? previousOwner, PlayerId? newOwner, VisibleCard? face)
        {
            Sequence = sequence;
            Kind = kind;
            From = from;
            To = to;
            PreviousOwner = previousOwner;
            NewOwner = newOwner;
            Face = face;
        }
        public long Sequence { get; }
        public CardDeckType Kind { get; }
        public CardZone From { get; }
        public CardZone To { get; }
        public PlayerId? PreviousOwner { get; }
        public PlayerId? NewOwner { get; }
        public VisibleCard? Face { get; }
    }
}
