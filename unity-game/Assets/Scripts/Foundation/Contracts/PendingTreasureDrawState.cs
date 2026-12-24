namespace Munchkin.Foundation.Contracts
{
    public sealed class PendingTreasureDrawState
    {
        public PendingTreasureDrawState(PlayerId recipient, int remaining, bool canResurrect, int revision,
            VisibleCard? resurrectCard = null)
        {
            Recipient = recipient;
            Remaining = remaining;
            CanResurrect = canResurrect;
            Revision = revision;
            ResurrectCard = resurrectCard;
        }
        public PlayerId Recipient { get; }
        public int Remaining { get; }
        public bool CanResurrect { get; }
        public int Revision { get; }
        public VisibleCard? ResurrectCard { get; }
    }
}
