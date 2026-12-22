namespace Munchkin.Foundation.Contracts
{
    public readonly struct OnTurnCompleted
    {
        public OnTurnCompleted(int turnNumber, PlayerId player)
        {
            TurnNumber = turnNumber;
            Player = player;
        }
        public int TurnNumber { get; }
        public PlayerId Player { get; }
    }

    /// <summary>Publishes the committed phase and active seat after a turn transition.</summary>
    public readonly struct TurnPhaseChangedEvent
    {
        public TurnPhaseChangedEvent(TurnPhase previousPhase, TurnPhase phase, PlayerId activePlayer, int turnNumber)
        {
            PreviousPhase = previousPhase;
            Phase = phase;
            ActivePlayer = activePlayer;
            TurnNumber = turnNumber;
        }

        public TurnPhase PreviousPhase { get; }
        public TurnPhase Phase { get; }
        public PlayerId ActivePlayer { get; }
        public int TurnNumber { get; }
    }

    /// <summary>Indicates why one player's request to enter Charity was refused.</summary>
    public readonly struct TradeDeliveryBlockedEvent
    {
        public TradeDeliveryBlockedEvent(PlayerId player, int pendingDeliveries)
        {
            Player = player;
            PendingDeliveries = pendingDeliveries;
        }

        public PlayerId Player { get; }
        public int PendingDeliveries { get; }
    }

    /// <summary>Reads authoritative delivery obligations outside the turn engine.</summary>
    public interface ITradeObligationQuery
    {
        bool IsCardSoftLocked(CardInstanceId cardId);
        int GetPendingDeliveryCount(PlayerId debtorId);
    }
}
