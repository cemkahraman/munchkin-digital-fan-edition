using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>Authorizes one owner-only Find a Map preview and at most one reorder per play.</summary>
    public sealed class PrivateDeckPeekService
    {
        private const string MapHandlerId = "find_a_map_peek_reorder_3";
        private const int MapCardCount = 3;
        private readonly CardDeckEngine _deck;
        private CardInstance _mapCard;
        private PlayerId _actor;
        private long _mapRevision;
        private long _doorVersion;
        private IReadOnlyList<VisibleCard> _preview = Array.Empty<VisibleCard>();
        private bool _open;

        public bool IsOpen => _open;
        public PlayerId? Actor => _open ? _actor : (PlayerId?)null;

        /// <summary>Uses the authoritative Door deck of a single match.</summary>
        public PrivateDeckPeekService(CardDeckEngine deck) =>
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));

        /// <summary>Opens a preview for the owner of a currently resolving map.</summary>
        public bool TryOpen(PlayerId actor, CardInstanceId mapCardId)
        {
            if (_open || !_deck.TryGetCard(mapCardId, out CardInstance card) ||
                card.OwnerId != actor || card.Zone != CardZone.Resolving ||
                !string.Equals(card.Definition.SpecialHandlerId, MapHandlerId, StringComparison.Ordinal))
                return false;
            if (ReferenceEquals(card, _mapCard) && card.Revision == _mapRevision)
                return false;

            var snapshots = new VisibleCard[Math.Min(MapCardCount, _deck.DoorCount)];
            for (int offset = 0; offset < snapshots.Length; offset++)
                snapshots[offset] = CardVisibilityProjector.Snapshot(_deck.PeekDoor(offset));

            _mapCard = card;
            _mapRevision = card.Revision;
            _actor = actor;
            _doorVersion = _deck.DoorVersion;
            _preview = Array.AsReadOnly(snapshots);
            _open = true;
            return true;
        }

        /// <summary>Gets the current preview only for the authorized actor.</summary>
        public IReadOnlyList<VisibleCard> GetPreview(PlayerId viewer) =>
            viewer == _actor && IsCurrent() ? _preview : Array.Empty<VisibleCard>();

        /// <summary>Applies a complete top-first permutation to the same unchanged Door deck.</summary>
        public bool TryApply(PlayerId actor, IReadOnlyList<CardInstanceId> topFirstOrder)
        {
            if (actor != _actor || !IsCurrent() || topFirstOrder == null || topFirstOrder.Count != _preview.Count)
                return false;

            var proposed = new CardInstance[_preview.Count];
            var ids = new HashSet<CardInstanceId>();
            for (int offset = 0; offset < proposed.Length; offset++)
            {
                CardInstanceId id = topFirstOrder[offset];
                if (!ids.Add(id) || !_deck.TryGetCard(id, out proposed[offset]) || !WasPreviewed(id))
                    return false;
            }

            _deck.ReorderDoorTop(proposed);
            _preview = Array.Empty<VisibleCard>();
            _open = false;
            return true;
        }

        /// <summary>Closes a revealed decision without restoring the spent map or changing deck order.</summary>
        public bool TryCancel(PlayerId actor)
        {
            if (!_open || actor != _actor) return false;
            _open = false;
            _preview = Array.Empty<VisibleCard>();
            return true;
        }

        private bool IsCurrent() =>
            _open && _mapCard != null && _mapCard.Revision == _mapRevision && _doorVersion == _deck.DoorVersion;

        private bool WasPreviewed(CardInstanceId id)
        {
            foreach (VisibleCard candidate in _preview)
                if (candidate.Id == id)
                    return true;
            return false;
        }
    }
}
