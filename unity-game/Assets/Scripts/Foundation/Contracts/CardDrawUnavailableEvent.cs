namespace Munchkin.Foundation.Contracts
{
    /// <summary>A draw ended with no remaining cards in the deck or discard pile.</summary>
    public readonly struct CardDrawUnavailableEvent
    {
        /// <summary>Reports an empty draw without exposing hidden card data.</summary>
        public CardDrawUnavailableEvent(CardDeckType deckType, PlayerId? playerId)
        {
            DeckType = deckType;
            PlayerId = playerId;
        }

        /// <summary>The exhausted deck.</summary>
        public CardDeckType DeckType { get; }

        /// <summary>The player drawing privately, when applicable.</summary>
        public PlayerId? PlayerId { get; }

        /// <summary>Localization key for the empty deck and discard action-log entry.</summary>
        public string MessageKey => "log.deck_and_discard_empty";
    }
}
