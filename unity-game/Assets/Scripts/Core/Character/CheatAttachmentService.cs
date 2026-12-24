using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Tracks Cheat! cards and removes them when their item leaves active equipment.</summary>
    public sealed class CheatAttachmentService : IDisposable
    {
        private readonly CardDeckEngine _deck;
        private readonly HirelingController _hirelings;
        private readonly EventSubscription _subscription;
        private readonly Dictionary<CardInstanceId, Attachment> _byItem = new Dictionary<CardInstanceId, Attachment>();
        private readonly Dictionary<CardInstanceId, CardInstanceId> _itemsByCheat = new Dictionary<CardInstanceId, CardInstanceId>();

        public CheatAttachmentService(CardDeckEngine deck, IDomainEventBus events, HirelingController hirelings)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _hirelings = hirelings ?? throw new ArgumentNullException(nameof(hirelings));
            if (events == null)
                throw new ArgumentNullException(nameof(events));
            _subscription = events.Subscribe<CardOwnershipOrZoneChangedEvent>(OnCardChanged);
        }

        /// <summary>Checks whether this item bypasses normal equipment slots and restrictions.</summary>
        public bool IsCheated(CardInstanceId item) => _byItem.ContainsKey(item);

        /// <summary>Gets the equipment item this Cheat! card is attached to.</summary>
        public bool TryGetTargetItem(CardInstanceId cheatId, out CardInstanceId itemId) =>
            _itemsByCheat.TryGetValue(cheatId, out itemId);

        public SavedLink[] CaptureLinks()
        {
            var links = new List<SavedLink>();
            foreach (var pair in _byItem)
                links.Add(new SavedLink("cheat", pair.Value.CheatId.Value, pair.Key.Value, pair.Value.Owner.Value));
            return links.ToArray();
        }

        public void RestoreLink(SavedLink link)
        {
            var owner = new PlayerId(link.Owner);
            var source = new CardInstanceId(link.Source);
            if (!link.Target.HasValue || !_deck.TryGetCard(source, out CardInstance cheat) ||
                cheat.OwnerId != owner || cheat.Zone != CardZone.Equipped ||
                cheat.Definition.SpecialHandlerId != "cheat_attach_to_item" ||
                !_deck.TryGetCard(new CardInstanceId(link.Target.Value), out CardInstance item) ||
                item.OwnerId != owner || item.Zone != CardZone.Equipped || item.Definition.Category != CardCategory.Equipment ||
                !_hirelings.TryClaimForCheat(item.Id))
                throw new ArgumentException("Invalid Cheat link.");
            _byItem.Add(item.Id, new Attachment(owner, source));
            _itemsByCheat.Add(source, item.Id);
        }

        /// <summary>Attaches a Cheat! card from hand and equips the item as one move.</summary>
        public bool TryAttach(PlayerId owner, CardInstanceId cheatId, CardInstanceId itemId,
            bool isOwnTurn, bool isInCombat, bool isAlive = true)
        {
            if (!isOwnTurn || isInCombat || !isAlive ||
                !_deck.TryGetCard(cheatId, out CardInstance cheat) || cheat.OwnerId != owner ||
                cheat.Zone != CardZone.InHand || cheat.Definition.SpecialHandlerId != "cheat_attach_to_item" ||
                !_deck.TryGetCard(itemId, out CardInstance item) || item.OwnerId != owner ||
                item.Definition.Category != CardCategory.Equipment ||
                item.Zone is not (CardZone.InHand or CardZone.InBackpack or CardZone.Equipped) ||
                !_hirelings.TryClaimForCheat(itemId))
                return false;

            _byItem.Add(itemId, new Attachment(owner, cheatId));
            _itemsByCheat.Add(cheatId, itemId);
            bool moved = item.Zone == CardZone.Equipped
                ? _deck.TryMove(cheatId, CardZone.Equipped, owner)
                : _deck.TryMoveBatch(new[] { new CardZoneMove(cheatId, CardZone.Equipped, owner),
                    new CardZoneMove(itemId, CardZone.Equipped, owner) });
            if (!moved)
                RemoveLink(itemId, cheatId);
            return moved;
        }

        /// <summary>Discards an owner's Cheat! cards before their items enter the death loot pool.</summary>
        public void ReleaseForDeath(PlayerId owner)
        {
            var items = new List<CardInstanceId>();
            foreach (var pair in _byItem)
            {
                if (pair.Value.Owner == owner)
                    items.Add(pair.Key);
            }

            foreach (CardInstanceId item in items)
            {
                if (_byItem.TryGetValue(item, out Attachment attachment))
                    DiscardCheat(item, attachment.CheatId, CardZoneChangeReason.DeathLooting);
            }
        }

        public void Dispose()
        {
            _subscription.Dispose();
            foreach (CardInstanceId item in _byItem.Keys)
                _hirelings.ReleaseCheatClaim(item);
            _byItem.Clear();
            _itemsByCheat.Clear();
        }

        private void OnCardChanged(in CardOwnershipOrZoneChangedEvent change)
        {
            if (_byItem.TryGetValue(change.CardId, out Attachment attachment))
            {
                if (change.NewOwnerId != attachment.Owner || change.NewZone != CardZone.Equipped)
                    DiscardCheat(change.CardId, attachment.CheatId, change.Reason);
                return;
            }

            if (_itemsByCheat.TryGetValue(change.CardId, out CardInstanceId item) &&
                (change.NewOwnerId != _byItem[item].Owner || change.NewZone != CardZone.Equipped))
                RemoveLink(item, change.CardId);
        }

        private void DiscardCheat(CardInstanceId item, CardInstanceId cheat, CardZoneChangeReason reason)
        {
            RemoveLink(item, cheat);
            _deck.TryMove(cheat, CardZone.InDiscard, null, reason);
        }

        private void RemoveLink(CardInstanceId item, CardInstanceId cheat)
        {
            _byItem.Remove(item);
            _itemsByCheat.Remove(cheat);
            _hirelings.ReleaseCheatClaim(item);
        }

        private readonly struct Attachment
        {
            public Attachment(PlayerId owner, CardInstanceId cheatId)
            {
                Owner = owner;
                CheatId = cheatId;
            }

            public PlayerId Owner { get; }
            public CardInstanceId CheatId { get; }
        }
    }
}
