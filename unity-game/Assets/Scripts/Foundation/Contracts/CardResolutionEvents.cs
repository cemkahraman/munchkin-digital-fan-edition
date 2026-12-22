namespace Munchkin.Foundation.Contracts
{
    /// <summary>Requests application of an uncancelled card's effect in server resolution order.</summary>
    public readonly struct CardEffectRequestedEvent
    {
        public CardEffectRequestedEvent(CardInstanceId cardId, PlayerId actorId, CardDefinition definition, CardInstanceId? targetId)
        {
            CardId = cardId;
            ActorId = actorId;
            Definition = definition;
            TargetId = targetId;
        }

        public CardInstanceId CardId { get; }
        public PlayerId ActorId { get; }
        public CardDefinition Definition { get; }
        public CardInstanceId? TargetId { get; }
    }

    /// <summary>Requests the level increase of an eligible player for a resolved card.</summary>
    public readonly struct CardLevelIncreaseRequestedEvent
    {
        public CardLevelIncreaseRequestedEvent(CardInstanceId cardId, PlayerId playerId, bool canGrantWinningLevel)
        {
            CardId = cardId;
            PlayerId = playerId;
            CanGrantWinningLevel = canGrantWinningLevel;
        }

        public CardInstanceId CardId { get; }
        public PlayerId PlayerId { get; }
        public bool CanGrantWinningLevel { get; }
    }
}
