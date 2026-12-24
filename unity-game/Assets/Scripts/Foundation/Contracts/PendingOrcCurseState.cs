namespace Munchkin.Foundation.Contracts
{
    /// <summary>An announced curse waiting for its Orc target to accept it or pay a level.</summary>
    public sealed class PendingOrcCurseState
    {
        public PendingOrcCurseState(PlayerId source, PlayerId target, VisibleCard curse,
            CardInstanceId chosenTarget, int revision, bool canPay)
        {
            Source = source;
            Target = target;
            Curse = curse;
            ChosenTarget = chosenTarget;
            Revision = revision;
            CanPay = canPay;
        }

        public PlayerId Source { get; }
        public PlayerId Target { get; }
        public VisibleCard Curse { get; }
        public CardInstanceId ChosenTarget { get; }
        public int Revision { get; }
        public bool CanPay { get; }
    }
}
