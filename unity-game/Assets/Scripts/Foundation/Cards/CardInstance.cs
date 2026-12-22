using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>One physical copy of a catalog card inside a match.</summary>
    public sealed class CardInstance
    {
        /// <summary>Creates a card in an initial zone for the authoritative simulation.</summary>
        public CardInstance(CardInstanceId id, CardDefinition definition, CardZone zone, PlayerId? ownerId = null)
        {
            Id = id;
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Zone = zone;
            OwnerId = ownerId;
            DeckType = definition.DeckType;
        }

        /// <summary>The physical identity, preserved even when the active definition changes.</summary>
        public CardInstanceId Id { get; }

        /// <summary>The active definition after any in-match transformation.</summary>
        public CardDefinition Definition { get; private set; }

        /// <summary>The original deck used for discard and reshuffle routing.</summary>
        public CardDeckType DeckType { get; }

        /// <summary>The unique active card zone.</summary>
        public CardZone Zone { get; private set; }

        /// <summary>The owning player when applicable.</summary>
        public PlayerId? OwnerId { get; private set; }

        internal long Revision { get; private set; }

        internal void Move(CardZone zone, PlayerId? ownerId, CardDefinition definition)
        {
            Zone = zone;
            OwnerId = ownerId;
            Definition = definition;
            Revision++;
        }
    }
}
