namespace Munchkin.Foundation.Contracts
{
    /// <summary>The mutually exclusive locations of a physical card within a match.</summary>
    public enum CardZone
    {
        InDeck,
        InHand,
        RevealedOnTable,
        Equipped,
        InBackpack,
        InCombat,
        Resolving,
        InDiscard,
        ExiledFromMatch
    }

    /// <summary>The states of the turn flow, including match setup and termination.</summary>
    public enum TurnPhase
    {
        MatchInit,
        StartOfTurnPrep,
        KickOpenTheDoor,
        LookForTroubleOrLootTheRoom,
        CombatSubflow,
        DeathLooting,
        PostActionAndTradeGate,
        Charity,
        TurnEndAutosave,
        TurnPaused,
        MatchWon,
        CharacterPreparation
    }

    /// <summary>Explains why a card moved or changed owners.</summary>
    public enum CardZoneChangeReason
    {
        SelfZoneMove,
        TradeDelivery,
        Stolen,
        Curse,
        Exiled,
        DeathLooting,
        NoCorpseLootingDeath,
        Sold,
        Charity,
        BadStuff,
        VoluntaryDiscard
    }
}
