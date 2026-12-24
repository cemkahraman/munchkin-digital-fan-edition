using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>States of a player's active Hireling and its optional locked item.</summary>
    public enum HirelingState
    {
        None,
        ActiveEmpty,
        ActiveCarryingLocked
    }

    /// <summary>Owns Hireling attachments for a match and reacts to authoritative card movement.</summary>
    public sealed class HirelingController : IDisposable
    {
        private readonly CardDeckEngine _deck;
        private readonly EventSubscription _subscription;
        private readonly Dictionary<PlayerId, Hireling> _active = new Dictionary<PlayerId, Hireling>();
        private readonly HashSet<CardInstanceId> _cheatedItems = new HashSet<CardInstanceId>();

        public HirelingController(CardDeckEngine deck, IDomainEventBus events)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            if (events == null)
                throw new ArgumentNullException(nameof(events));
            _subscription = events.Subscribe<CardOwnershipOrZoneChangedEvent>(OnCardChanged);
        }

        public HirelingState GetState(PlayerId owner) =>
            !_active.TryGetValue(owner, out Hireling hireling) ? HirelingState.None :
            hireling.ItemId.HasValue ? HirelingState.ActiveCarryingLocked : HirelingState.ActiveEmpty;

        /// <summary>Gets the physical item held by the hireling.</summary>
        public bool TryGetCarriedItem(PlayerId owner, out CardInstanceId item)
        {
            if (_active.TryGetValue(owner, out Hireling hireling) && hireling.ItemId.HasValue)
            {
                item = hireling.ItemId.Value;
                return true;
            }

            item = default;
            return false;
        }

        /// <summary>Gets the physical item carried by a specific Hireling card instance.</summary>
        public bool TryGetCarriedItemByHireling(CardInstanceId hirelingId, out CardInstanceId itemId)
        {
            foreach (Hireling hireling in _active.Values)
            {
                if (hireling.CardId == hirelingId && hireling.ItemId.HasValue)
                {
                    itemId = hireling.ItemId.Value;
                    return true;
                }
            }

            itemId = default;
            return false;
        }

        /// <summary>Checks whether an item is carried and therefore exempt from equipment slots.</summary>
        public bool IsCarried(CardInstanceId item) =>
            _deck.TryGetCard(item, out CardInstance card) &&
            card.OwnerId is PlayerId owner && TryGetCarriedItem(owner, out CardInstanceId carried) &&
            carried == item;

        /// <summary>Gets the printed bonus of an active Hireling.</summary>
        public int GetBaseBonus(PlayerId owner) =>
            _active.TryGetValue(owner, out Hireling hireling) &&
            _deck.TryGetCard(hireling.CardId, out CardInstance card) ? card.Definition.Bonus.BaseBonus : 0;

        /// <summary>Plays a single Hireling from hand during the owner's equipment action window.</summary>
        public bool TryPlay(PlayerId owner, CardInstanceId hirelingId, bool isOwnTurn, bool isInCombat, bool isAlive = true)
        {
            if (!CanEdit(isOwnTurn, isInCombat, isAlive) || _active.ContainsKey(owner) ||
                !_deck.TryGetCard(hirelingId, out CardInstance card) || card.OwnerId != owner ||
                card.Zone != CardZone.InHand || card.Definition.SpecialHandlerId != "hireling")
                return false;

            _active.Add(owner, new Hireling(hirelingId, null));
            if (_deck.TryMove(hirelingId, CardZone.Equipped, owner))
                return true;

            _active.Remove(owner);
            return false;
        }

        /// <summary>Assigns one permanent item to an empty Hireling.</summary>
        public bool TryCarry(PlayerId owner, CardInstanceId itemId, bool isOwnTurn, bool isInCombat, bool isAlive = true)
        {
            if (!CanEdit(isOwnTurn, isInCombat, isAlive) || !_active.TryGetValue(owner, out Hireling hireling) ||
                hireling.ItemId.HasValue || _cheatedItems.Contains(itemId) ||
                !_deck.TryGetCard(itemId, out CardInstance item) || item.OwnerId != owner ||
                item.Definition.Category != CardCategory.Equipment ||
                item.Zone is not (CardZone.InHand or CardZone.InBackpack or CardZone.Equipped))
                return false;

            _active[owner] = new Hireling(hireling.CardId, itemId);
            if (item.Zone == CardZone.Equipped || _deck.TryMove(itemId, CardZone.Equipped, owner))
                return true;

            _active[owner] = hireling;
            return false;
        }

        /// <summary>Discards a Hireling and leaves the previously carried item in the backpack.</summary>
        public bool TryRelease(PlayerId owner, bool isOwnTurn, bool isInCombat, bool isAlive = true) =>
            CanEdit(isOwnTurn, isInCombat, isAlive) && End(owner, CardZone.InBackpack, CardZoneChangeReason.VoluntaryDiscard);

        /// <summary>Discards a Hireling and its item when an escape sacrifice is authorised.</summary>
        public bool TrySacrifice(PlayerId owner, bool isEscapeRollWindow) =>
            isEscapeRollWindow && End(owner, CardZone.InDiscard, CardZoneChangeReason.VoluntaryDiscard);

        /// <summary>Discards a Hireling and its item when a card kills the Hireling.</summary>
        public bool TryKill(PlayerId owner) => End(owner, CardZone.InDiscard, CardZoneChangeReason.Curse);

        /// <summary>Releases the relation while leaving both cards available for the owner's death loot.</summary>
        public void ReleaseForDeath(PlayerId owner) => _active.Remove(owner);

        public SavedLink[] CaptureLinks()
        {
            var links = new List<SavedLink>();
            foreach (var pair in _active)
                links.Add(new SavedLink("hireling", pair.Value.CardId.Value, pair.Value.ItemId?.Value, pair.Key.Value));
            return links.ToArray();
        }

        public void RestoreLink(SavedLink link)
        {
            var owner = new PlayerId(link.Owner);
            var source = new CardInstanceId(link.Source);
            CardInstanceId? target = link.Target.HasValue ? new CardInstanceId(link.Target.Value) : (CardInstanceId?)null;
            if (!_deck.TryGetCard(source, out CardInstance card) || card.OwnerId != owner ||
                card.Zone != CardZone.Equipped || card.Definition.SpecialHandlerId != "hireling" ||
                (target.HasValue && (!_deck.TryGetCard(target.Value, out CardInstance item) ||
                    item.OwnerId != owner || item.Zone != CardZone.Equipped || item.Definition.Category != CardCategory.Equipment)))
                throw new ArgumentException("Invalid Hireling link.");
            _active.Add(owner, new Hireling(source, target));
        }

        public void Dispose() => _subscription.Dispose();

        internal bool TryClaimForCheat(CardInstanceId item) => !IsCarried(item) && _cheatedItems.Add(item);

        internal void ReleaseCheatClaim(CardInstanceId item) => _cheatedItems.Remove(item);

        private bool End(PlayerId owner, CardZone itemZone, CardZoneChangeReason reason)
        {
            if (!_active.TryGetValue(owner, out Hireling hireling))
                return false;

            var discard = new CardZoneMove(hireling.CardId, CardZone.InDiscard, null, reason);
            _active.Remove(owner);
            bool moved = hireling.ItemId.HasValue
                ? _deck.TryMoveBatch(new[] { discard, new CardZoneMove(hireling.ItemId.Value, itemZone,
                    itemZone == CardZone.InBackpack ? owner : (PlayerId?)null, reason) })
                : _deck.TryMove(hireling.CardId, CardZone.InDiscard, null, reason);
            if (!moved)
                _active[owner] = hireling;
            return moved;
        }

        private void OnCardChanged(in CardOwnershipOrZoneChangedEvent change)
        {
            if (!(change.PreviousOwnerId is PlayerId owner) || !_active.TryGetValue(owner, out Hireling hireling) ||
                (change.NewOwnerId == owner && change.NewZone == CardZone.Equipped))
                return;

            if (change.CardId == hireling.CardId)
            {
                _active.Remove(owner);
                if (hireling.ItemId.HasValue)
                    _deck.TryMove(hireling.ItemId.Value, CardZone.InDiscard, null, change.Reason);
            }
            else if (change.CardId == hireling.ItemId)
            {
                if (change.NewOwnerId.HasValue && change.NewOwnerId != owner)
                {
                    _active.Remove(owner);
                    _deck.TryMove(hireling.CardId, CardZone.InDiscard, null, change.Reason);
                }
                else
                {
                    _active[owner] = new Hireling(hireling.CardId, null);
                }
            }
        }

        private static bool CanEdit(bool isOwnTurn, bool isInCombat, bool isAlive) =>
            isOwnTurn && !isInCombat && isAlive;

        private readonly struct Hireling
        {
            public Hireling(CardInstanceId cardId, CardInstanceId? itemId)
            {
                CardId = cardId;
                ItemId = itemId;
            }

            public CardInstanceId CardId { get; }
            public CardInstanceId? ItemId { get; }
        }
    }
}
