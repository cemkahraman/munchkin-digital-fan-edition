namespace Munchkin.Foundation.Contracts
{
    /// <summary>Announces that one player entered death and is awaiting their own next turn.</summary>
    public readonly struct PlayerDiedEvent
    {
        public PlayerDiedEvent(PlayerId playerId, bool noCorpseLooting)
        {
            PlayerId = playerId;
            NoCorpseLooting = noCorpseLooting;
        }

        public PlayerId PlayerId { get; }
        public bool NoCorpseLooting { get; }
    }
}
