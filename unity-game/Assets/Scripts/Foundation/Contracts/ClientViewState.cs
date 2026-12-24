using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>A copy of the card values authorized for one recipient.</summary>
    public readonly struct VisibleCard
    {
        /// <summary>Creates a card snapshot with no reference to mutable simulation state.</summary>
        public VisibleCard(CardInstanceId id, string cardId, PlayerId? ownerId, CardZone zone, CardDeckType deckType,
            bool cursed = false, bool cheated = false, bool hirelingCarried = false, CardInstanceId? attachedToCardId = null)
        {
            Id = id;
            CardId = cardId;
            OwnerId = ownerId;
            Zone = zone;
            DeckType = deckType;
            Cursed = cursed;
            Cheated = cheated;
            HirelingCarried = hirelingCarried;
            AttachedToCardId = attachedToCardId;
        }

        /// <summary>The identity of the physical card.</summary>
        public CardInstanceId Id { get; }

        /// <summary>The card definition key.</summary>
        public string CardId { get; }

        /// <summary>The card owner when applicable.</summary>
        public PlayerId? OwnerId { get; }

        /// <summary>The projected card zone.</summary>
        public CardZone Zone { get; }

        /// <summary>The card's deck of origin.</summary>
        public CardDeckType DeckType { get; }
        public bool Cursed { get; }
        public bool Cheated { get; }
        public bool HirelingCarried { get; }
        public CardInstanceId? AttachedToCardId { get; }
    }

    /// <summary>The read-only card projection for one authenticated recipient.</summary>
    public sealed class ClientViewState
    {
        /// <summary>Captures the data already authorized by the server's visibility projector.</summary>
        public ClientViewState(
            PlayerId viewer, IEnumerable<VisibleCard> cards, IDictionary<PlayerId, int> handCounts,
            IEnumerable<VisibleCard> privateDoorPeek,
            IDictionary<PlayerId, int> handDoorCounts = null,
            IDictionary<PlayerId, int> handTreasureCounts = null)
        {
            Viewer = viewer;
            Cards = Array.AsReadOnly(cards.ToArray());
            HandCounts = new System.Collections.ObjectModel.ReadOnlyDictionary<PlayerId, int>(
                new Dictionary<PlayerId, int>(handCounts));
            HandDoorCounts = new System.Collections.ObjectModel.ReadOnlyDictionary<PlayerId, int>(
                handDoorCounts != null ? new Dictionary<PlayerId, int>(handDoorCounts) : new Dictionary<PlayerId, int>());
            HandTreasureCounts = new System.Collections.ObjectModel.ReadOnlyDictionary<PlayerId, int>(
                handTreasureCounts != null ? new Dictionary<PlayerId, int>(handTreasureCounts) : new Dictionary<PlayerId, int>());
            PrivateDoorPeek = Array.AsReadOnly(privateDoorPeek.ToArray());
        }

        /// <summary>The seat authorized to receive the view.</summary>
        public PlayerId Viewer { get; }

        /// <summary>Public cards and the viewer's own hand.</summary>
        public IReadOnlyList<VisibleCard> Cards { get; }

        /// <summary>Known seat hand sizes. A seat with no entries holds no cards.</summary>
        public IReadOnlyDictionary<PlayerId, int> HandCounts { get; }

        /// <summary>Known seat Door card counts in hand.</summary>
        public IReadOnlyDictionary<PlayerId, int> HandDoorCounts { get; }

        /// <summary>Known seat Treasure card counts in hand.</summary>
        public IReadOnlyDictionary<PlayerId, int> HandTreasureCounts { get; }

        /// <summary>The private top-of-Door preview authorized only by Find a Map.</summary>
        public IReadOnlyList<VisibleCard> PrivateDoorPeek { get; }
    }
}
