using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>Keeps physical item enhancers tied to their permanent host and subscribed to match moves.</summary>
    public sealed class ItemEnhancerTracker : IDisposable
    {
        private readonly CardDeckEngine _deck;
        private readonly EventSubscription _subscription;
        private readonly Dictionary<CardInstanceId, CardInstanceId> _hosts = new Dictionary<CardInstanceId, CardInstanceId>();
        private readonly List<CardInstanceId> _followers = new List<CardInstanceId>();

        public ItemEnhancerTracker(CardDeckEngine deck, IDomainEventBus events)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            if (events == null)
                throw new ArgumentNullException(nameof(events));
            _subscription = events.Subscribe<CardOwnershipOrZoneChangedEvent>(OnCardChanged);
        }

        /// <summary>Attaches an enhancer from the owner's hand to an active item giving a positive bonus.</summary>
        public bool TryAttach(PlayerId actorId, CardInstanceId enhancerId, CardInstanceId hostId, in CardBonusIdentity identity,
            bool ignoreRestrictions = false, bool hasCursedThingy = false)
        {
            if (_hosts.ContainsKey(enhancerId) ||
                !_deck.TryGetCard(enhancerId, out CardInstance enhancer) ||
                !_deck.TryGetCard(hostId, out CardInstance host))
                return false;
            if (enhancer.OwnerId != actorId || enhancer.Zone != CardZone.InHand ||
                enhancer.Definition.Category != CardCategory.ItemEnhancer || enhancer.Definition.EnhancerData == null ||
                host.OwnerId != actorId || host.Zone != CardZone.Equipped || host.Definition.Category != CardCategory.Equipment ||
                CardBonusCalculator.Calculate(host.Definition, in identity, ignoreRestrictions, hasCursedThingy) <= 0)
                return false;

            _hosts.Add(enhancerId, hostId);
            if (_deck.TryMove(enhancerId, CardZone.Equipped, actorId))
                return true;
            _hosts.Remove(enhancerId);
            return false;
        }

        /// <summary>Gets the permanent host item this enhancer is attached to.</summary>
        public bool TryGetHost(CardInstanceId enhancerId, out CardInstanceId hostId) =>
            _hosts.TryGetValue(enhancerId, out hostId);

        /// <summary>Returns the underlying sum of the enhancers still attached to this host.</summary>
        public int GetAttachedBonus(CardInstanceId hostId)
        {
            int total = 0;
            foreach (var link in _hosts)
            {
                if (link.Value == hostId && _deck.TryGetCard(link.Key, out CardInstance enhancer))
                    total += enhancer.Definition.EnhancerData.ItemBonusDelta;
            }
            return total;
        }

        /// <summary>Releases the match event subscription.</summary>
        public void Dispose() => _subscription.Dispose();

        public SavedLink[] CaptureLinks()
        {
            var links = new List<SavedLink>();
            foreach (var pair in _hosts)
                links.Add(new SavedLink("enhancer", pair.Key.Value, pair.Value.Value,
                    _deck.Cards[pair.Key.Value - 1].OwnerId.Value.Value));
            return links.ToArray();
        }

        public void RestoreLink(SavedLink link)
        {
            var source = new CardInstanceId(link.Source);
            if (!link.Target.HasValue || !_deck.TryGetCard(source, out CardInstance enhancer) ||
                !_deck.TryGetCard(new CardInstanceId(link.Target.Value), out CardInstance host) ||
                enhancer.Definition.Category != CardCategory.ItemEnhancer || enhancer.Definition.EnhancerData == null ||
                host.Definition.Category != CardCategory.Equipment || enhancer.Zone != CardZone.Equipped ||
                host.Zone is not (CardZone.Equipped or CardZone.InBackpack) || enhancer.OwnerId != new PlayerId(link.Owner) ||
                host.OwnerId != enhancer.OwnerId)
                throw new ArgumentException("Invalid enhancer link.");
            _hosts.Add(source, host.Id);
        }

        private void OnCardChanged(in CardOwnershipOrZoneChangedEvent change)
        {
            if (_hosts.ContainsKey(change.CardId))
            {
                if (change.NewZone != CardZone.Equipped)
                    _hosts.Remove(change.CardId);
                return;
            }

            bool discard = change.NewZone == CardZone.InDiscard || change.NewZone == CardZone.ExiledFromMatch;
            bool ownerChanged = change.PreviousOwnerId != change.NewOwnerId;
            if (!discard && !ownerChanged)
                return;

            // Snapshot matching IDs before raising the followers' own move events.
            int firstFollower = _followers.Count;
            foreach (var link in _hosts)
            {
                if (link.Value == change.CardId)
                    _followers.Add(link.Key);
            }
            bool keep = !discard && change.NewOwnerId.HasValue && IsTransfer(change.Reason);
            int end = _followers.Count;
            try
            {
                for (int index = firstFollower; index < end; index++)
                    MoveFollower(_followers[index], change.NewOwnerId, keep, change.Reason);
            }
            finally
            {
                _followers.RemoveRange(firstFollower, end - firstFollower);
            }
        }

        private void MoveFollower(CardInstanceId enhancerId, PlayerId? newOwner, bool keep, CardZoneChangeReason reason)
        {
            if (keep && _deck.TryMove(enhancerId, CardZone.Equipped, newOwner, reason))
                return;
            _deck.TryMove(enhancerId, CardZone.InDiscard, null, reason);
            _hosts.Remove(enhancerId);
        }

        private static bool IsTransfer(CardZoneChangeReason reason) => reason == CardZoneChangeReason.Stolen ||
            reason == CardZoneChangeReason.TradeDelivery || reason == CardZoneChangeReason.DeathLooting;
    }
}
