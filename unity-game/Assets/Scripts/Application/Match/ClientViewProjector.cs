using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Public snapshot containing only cards visible to the entire table.</summary>
    public sealed class PublicTableDeltaDto
    {
        internal PublicTableDeltaDto(List<VisibleCard> cards) => Cards = cards.AsReadOnly();

        public IReadOnlyList<VisibleCard> Cards { get; }
    }

    /// <summary>Creates audience-specific state from authoritative cards.</summary>
    public sealed class ClientViewProjector
    {
        private readonly CardVisibilityProjector _cards = new CardVisibilityProjector();

        public ClientViewState Project(IEnumerable<CardInstance> cards, PlayerId viewer, PrivateDeckPeekService peek = null) =>
            _cards.Project(cards, viewer, peek);

        public PublicTableDeltaDto ProjectPublic(IEnumerable<CardInstance> cards)
        {
            if (cards == null)
                throw new ArgumentNullException(nameof(cards));

            var visible = new List<VisibleCard>();
            foreach (CardInstance card in cards)
            {
                if (CardVisibilityProjector.IsPublic(card.Zone))
                    visible.Add(new VisibleCard(card.Id, card.Definition.CardId, card.OwnerId, card.Zone, card.Definition.DeckType));
            }

            return new PublicTableDeltaDto(visible);
        }
    }
}
