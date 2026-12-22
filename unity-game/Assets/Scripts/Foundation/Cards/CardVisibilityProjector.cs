using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>Projects only data available to one seat, with the same rules for the Host.</summary>
    public sealed class CardVisibilityProjector
    {
        /// <summary>Builds a recipient-specific snapshot without revealing opponents' cards or deck order.</summary>
        public ClientViewState Project(
            IEnumerable<CardInstance> cards, PlayerId viewer, PrivateDeckPeekService mapPeek = null)
        {
            if (cards == null)
                throw new ArgumentNullException(nameof(cards));

            var visible = new List<VisibleCard>();
            var counts = new Dictionary<PlayerId, int>();
            var doorCounts = new Dictionary<PlayerId, int>();
            var treasureCounts = new Dictionary<PlayerId, int>();
            foreach (CardInstance card in cards)
            {
                if (card.Zone == CardZone.InHand && card.OwnerId is PlayerId owner)
                {
                    counts.TryGetValue(owner, out int count);
                    counts[owner] = count + 1;
                    if (card.DeckType == CardDeckType.Door)
                    {
                        doorCounts.TryGetValue(owner, out int dc);
                        doorCounts[owner] = dc + 1;
                    }
                    else
                    {
                        treasureCounts.TryGetValue(owner, out int tc);
                        treasureCounts[owner] = tc + 1;
                    }
                    if (owner == viewer)
                        visible.Add(Snapshot(card));
                }
                else if (IsPublic(card.Zone))
                {
                    visible.Add(Snapshot(card));
                }
            }

            return new ClientViewState(viewer, visible, counts, mapPeek?.GetPreview(viewer) ?? Array.Empty<VisibleCard>(),
                doorCounts, treasureCounts);
        }

        /// <summary>Checks if a card zone is visible to every seat.</summary>
        public static bool IsPublic(CardZone zone) =>
            zone is CardZone.RevealedOnTable or CardZone.Equipped or CardZone.InBackpack
                or CardZone.InCombat or CardZone.Resolving or CardZone.InDiscard or CardZone.ExiledFromMatch;

        internal static VisibleCard Snapshot(CardInstance card) =>
            new VisibleCard(card.Id, card.Definition.CardId, card.OwnerId, card.Zone, card.DeckType);
    }
}
