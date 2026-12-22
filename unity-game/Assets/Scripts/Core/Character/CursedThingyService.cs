using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Owns persistent item curses and enforces their movement lock at the deck boundary.</summary>
    public sealed class CursedThingyService : IDisposable
    {
        private readonly CardDeckEngine _deck;
        private readonly IDomainEventBus _events;
        private readonly HashSet<CardInstanceId> _items = new HashSet<CardInstanceId>();
        private readonly EventSubscription _subscription;
        private readonly IDisposable _moveGuard;

        public CursedThingyService(CardDeckEngine deck, IDomainEventBus events)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _subscription = events.Subscribe<CardOwnershipOrZoneChangedEvent>(OnCardChanged);
            _moveGuard = deck.RegisterMoveGuard(AllowsMove);
        }

        public bool HasCurse(CardInstanceId card) => _items.Contains(card);
        public IReadOnlyList<CardInstanceId> Capture() => Array.AsReadOnly(_items.OrderBy(id => id.Value).ToArray());

        public bool TryApply(CardInstanceId item)
        {
            if (!_deck.TryGetCard(item, out CardInstance card) || card.Zone != CardZone.Equipped ||
                !card.OwnerId.HasValue || card.Definition.Category != CardCategory.Equipment || !_items.Add(item))
                return false;
            _events.Publish(new CardCurseStateChangedEvent(item, true));
            return true;
        }

        public bool TryCleanse(CardInstanceId item)
        {
            if (!_items.Remove(item))
                return false;
            _events.Publish(new CardCurseStateChangedEvent(item, false));
            return true;
        }

        public void CleanseForDeath(PlayerId owner)
        {
            foreach (CardInstanceId item in _items.Where(id => _deck.TryGetCard(id, out CardInstance card) &&
                card.OwnerId == owner).ToArray())
                TryCleanse(item);
        }

        public void ValidateRestore(IEnumerable<CardInstanceId> items)
        {
            var ids = items.ToArray();
            if (ids.Distinct().Count() != ids.Length || ids.Any(id => !_deck.TryGetCard(id, out CardInstance card) ||
                card.Zone != CardZone.Equipped || !card.OwnerId.HasValue || card.Definition.Category != CardCategory.Equipment))
                throw new ArgumentException("Invalid persistent item curse state.");
        }

        public void Restore(IEnumerable<CardInstanceId> items)
        {
            var ids = items.ToArray();
            ValidateRestore(ids);
            _items.Clear();
            foreach (CardInstanceId id in ids)
                _items.Add(id);
        }

        private bool AllowsMove(CardInstanceId id, CardZone zone, PlayerId? owner, CardZoneChangeReason reason)
        {
            if (!_items.Contains(id))
                return true;
            if (reason is CardZoneChangeReason.DeathLooting or CardZoneChangeReason.NoCorpseLootingDeath)
                return true;
            if (reason == CardZoneChangeReason.Stolen)
                return owner.HasValue && _deck.TryGetCard(id, out CardInstance card) && card.OwnerId != owner;
            return reason is CardZoneChangeReason.Curse or CardZoneChangeReason.BadStuff &&
                zone is CardZone.InDiscard or CardZone.ExiledFromMatch;
        }

        private void OnCardChanged(in CardOwnershipOrZoneChangedEvent change)
        {
            if (change.PreviousOwnerId != change.NewOwnerId ||
                change.NewZone is CardZone.InDiscard or CardZone.ExiledFromMatch)
                TryCleanse(change.CardId);
        }

        public void Dispose()
        {
            _subscription.Dispose();
            _moveGuard.Dispose();
        }
    }
}
