using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>One member of an atomic card movement.</summary>
    public readonly struct CardZoneMove
    {
        public CardZoneMove(CardInstanceId id, CardZone zone, PlayerId? ownerId,
            CardZoneChangeReason reason = CardZoneChangeReason.SelfZoneMove)
        {
            Id = id;
            Zone = zone;
            OwnerId = ownerId;
            Reason = reason;
        }

        public CardInstanceId Id { get; }
        public CardZone Zone { get; }
        public PlayerId? OwnerId { get; }
        public CardZoneChangeReason Reason { get; }
    }

    /// <summary>The server-side card operations used by match rules.</summary>
    public interface ICardDeckEngine
    {
        /// <summary>Gets the authoritative collection of physical cards.</summary>
        IReadOnlyList<CardInstance> Cards { get; }

        /// <summary>Gets a card by its physical identity.</summary>
        bool TryGetCard(CardInstanceId id, out CardInstance card);

        /// <summary>Draws cards for one player from the given deck.</summary>
        IReadOnlyList<CardInstance> Draw(CardDeckType deckType, PlayerId playerId, int count);

        /// <summary>Moves a card while validating its zone and ownership.</summary>
        bool TryMove(CardInstanceId id, CardZone newZone, PlayerId? newOwnerId,
            CardZoneChangeReason reason = CardZoneChangeReason.SelfZoneMove);

        /// <summary>Validates all moves, commits them together, and then publishes their events.</summary>
        bool TryMoveBatch(IReadOnlyList<CardZoneMove> moves);
    }

    /// <summary>The authoritative card collection, ordered decks and discard piles for one match.</summary>
    public sealed class CardDeckEngine : ICardDeckEngine
    {
        private readonly ulong _matchSeed;
        private readonly IDomainEventBus _bus;
        private readonly Dictionary<CardInstanceId, CardInstance> _byId = new Dictionary<CardInstanceId, CardInstance>();
        private readonly DeckState _door = new DeckState();
        private readonly DeckState _treasure = new DeckState();
        private bool _initialHandsDealt;
        private readonly List<Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool>> _moveGuards =
            new List<Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool>>();

        /// <summary>Registers a match-owned rule applied before any voluntary or forced card movement.</summary>
        public IDisposable RegisterMoveGuard(Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool> guard)
        {
            if (guard == null)
                throw new ArgumentNullException(nameof(guard));
            _moveGuards.Add(guard);
            return new MoveGuardRegistration(_moveGuards, guard);
        }

        private sealed class MoveGuardRegistration : IDisposable
        {
            private readonly List<Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool>> _guards;
            private readonly Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool> _guard;
            public MoveGuardRegistration(List<Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool>> guards,
                Func<CardInstanceId, CardZone, PlayerId?, CardZoneChangeReason, bool> guard)
            {
                _guards = guards;
                _guard = guard;
            }
            public void Dispose() => _guards.Remove(_guard);
        }

        private bool AllowsMove(CardInstanceId id, CardZone zone, PlayerId? owner, CardZoneChangeReason reason) =>
            _moveGuards.All(guard => guard(id, zone, owner, reason));

        /// <summary>Expands the selected catalog into physical cards and shuffles both decks.</summary>
        public CardDeckEngine(ulong matchSeed, LoadedCardCatalog catalog, IDomainEventBus bus)
            : this(matchSeed, (catalog ?? throw new ArgumentNullException(nameof(catalog))).CardsById.Values, bus)
        {
        }

        /// <summary>Expands the selected definitions and shuffles both decks.</summary>
        public CardDeckEngine(ulong matchSeed, IEnumerable<CardDefinition> definitions, IDomainEventBus bus)
        {
            if (matchSeed == 0)
                throw new ArgumentOutOfRangeException(nameof(matchSeed));
            if (definitions == null)
                throw new ArgumentNullException(nameof(definitions));

            _matchSeed = matchSeed;
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            var cards = new List<CardInstance>();
            foreach (CardDefinition definition in definitions.OrderBy(definition => definition.CardId, StringComparer.Ordinal))
            {
                for (int copy = 0; copy < definition.CopyCount; copy++)
                {
                    var card = new CardInstance(new CardInstanceId(cards.Count + 1), definition, CardZone.InDeck);
                    cards.Add(card);
                    _byId.Add(card.Id, card);
                    GetDeck(card.DeckType).AddToDeck(card);
                }
            }

            Cards = cards.AsReadOnly();
            Shuffle(CardDeckType.Door, _door);
            Shuffle(CardDeckType.Treasure, _treasure);
        }

        /// <summary>The full authoritative collection. Project it before exposing any client view.</summary>
        public IReadOnlyList<CardInstance> Cards { get; }

        public SavedCard[] CaptureCards() => Cards.Select(card => new SavedCard(card.Id.Value,
            card.Definition.CardId, card.Zone, card.OwnerId?.Value)).ToArray();

        public SavedDeck[] CaptureDecks() => new[] { CaptureDeck(CardDeckType.Door), CaptureDeck(CardDeckType.Treasure) };

        private SavedDeck CaptureDeck(CardDeckType kind)
        {
            DeckState deck = GetDeck(kind);
            return new SavedDeck(kind, deck.ShuffleCounter,
                Enumerable.Range(0, deck.Count).Select(index => deck.Peek(index).Id.Value),
                deck.CopyDiscard().Select(card => card.Id.Value));
        }

        public static CardDeckEngine Restore(MatchSnapshot snapshot, LoadedCardCatalog catalog, IDomainEventBus events)
        {
            var deck = new CardDeckEngine(snapshot.MatchSeed, catalog, events);
            if (snapshot.Cards.Count != deck.Cards.Count || snapshot.Decks.Count != 2 ||
                snapshot.Decks.Select(item => item.Kind).Distinct().Count() != 2)
                throw new ArgumentException("Saved card conservation failed.");
            var owners = new HashSet<int>(snapshot.Seats.Select(seat => seat.Id));
            foreach (SavedCard saved in snapshot.Cards)
            {
                if (!deck.TryGetCard(new CardInstanceId(saved.Id), out CardInstance card) ||
                    !catalog.CardsById.TryGetValue(saved.DefinitionId, out CardDefinition definition) ||
                    (definition.CardId != card.Definition.CardId &&
                        (card.Definition.Category != CardCategory.Monster || definition.Category != CardCategory.Equipment)) ||
                    saved.Zone is CardZone.InCombat or CardZone.Resolving or CardZone.RevealedOnTable ||
                    (saved.Owner.HasValue && !owners.Contains(saved.Owner.Value)) ||
                    ((saved.Zone is CardZone.InHand or CardZone.Equipped or CardZone.InBackpack) != saved.Owner.HasValue) ||
                    (saved.Zone == CardZone.InBackpack && definition.Category != CardCategory.Equipment))
                    throw new ArgumentException("Invalid saved card state.");
                card.Move(saved.Zone, saved.Owner.HasValue ? new PlayerId(saved.Owner.Value) : (PlayerId?)null, definition);
            }
            foreach (SavedDeck saved in snapshot.Decks)
            {
                var deckIds = saved.TopFirst.Concat(saved.DiscardTopFirst).ToArray();
                if (deckIds.Distinct().Count() != deckIds.Length ||
                    !new HashSet<int>(deck.Cards.Where(card => card.DeckType == saved.Kind &&
                        card.Zone is CardZone.InDeck or CardZone.InDiscard).Select(card => card.Id.Value)).SetEquals(deckIds))
                    throw new ArgumentException("Invalid saved deck order.");
                CardInstance[] top = saved.TopFirst.Select(id => deck._byId[new CardInstanceId(id)]).ToArray();
                CardInstance[] discard = saved.DiscardTopFirst.Select(id => deck._byId[new CardInstanceId(id)]).ToArray();
                if (top.Any(card => card.Zone != CardZone.InDeck || card.DeckType != saved.Kind) ||
                    discard.Any(card => card.Zone != CardZone.InDiscard || card.DeckType != saved.Kind))
                    throw new ArgumentException("Saved zones and deck order disagree.");
                deck.GetDeck(saved.Kind).Restore(top, discard, saved.ShuffleCounter);
            }
            deck._initialHandsDealt = true;
            return deck;
        }

        /// <summary>Gets one card by its physical identity.</summary>
        public bool TryGetCard(CardInstanceId id, out CardInstance card) => _byId.TryGetValue(id, out card);

        /// <summary>Returns the number of cards still in the selected deck.</summary>
        public int DeckCount(CardDeckType deckType) => GetDeck(deckType).Count;

        /// <summary>Returns the number of discard reshuffles for the selected deck.</summary>
        public int ShuffleCounter(CardDeckType deckType) => GetDeck(deckType).ShuffleCounter;

        /// <summary>Returns the discard pile in last-in, first-out order.</summary>
        public IReadOnlyList<CardInstance> ReadDiscard(CardDeckType deckType) =>
            Array.AsReadOnly(GetDeck(deckType).CopyDiscard());

        /// <summary>Deals four Door and four Treasure cards to every player exactly once.</summary>
        public void DealInitialHands(IReadOnlyList<PlayerId> players)
        {
            if (players == null)
                throw new ArgumentNullException(nameof(players));
            if (_initialHandsDealt)
                throw new InvalidOperationException("Initial hands have already been dealt.");
            if (players.Count < 3 || players.Count > 6 || new HashSet<PlayerId>(players).Count != players.Count)
                throw new ArgumentException("Initial dealing requires three to six distinct players.", nameof(players));

            int requiredPerDeck = 4 * players.Count;
            if (_door.Count < requiredPerDeck || _treasure.Count < requiredPerDeck)
                throw new InvalidOperationException("Both decks must contain enough cards to deal each initial hand.");

            _initialHandsDealt = true;
            foreach (PlayerId player in players)
            {
                Draw(CardDeckType.Door, player, 4);
                Draw(CardDeckType.Treasure, player, 4);
            }
        }

        /// <summary>Draws up to the requested count, reshuffling only eligible discard cards as needed.</summary>
        public IReadOnlyList<CardInstance> Draw(CardDeckType deckType, PlayerId playerId, int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            DeckState deck = GetDeck(deckType);
            var drawn = new List<CardInstance>(Math.Min(count, Cards.Count));
            while (drawn.Count < count && TryDrawTop(deckType, deck, CardZone.InHand, playerId, out CardInstance card))
                drawn.Add(card);

            return drawn.AsReadOnly();
        }

        /// <summary>Reveals the top Door card in the public table zone.</summary>
        public bool TryRevealDoor(out CardInstance card) =>
            TryDrawTop(CardDeckType.Door, _door, CardZone.RevealedOnTable, null, out card);

        /// <summary>Moves a card through the legal table transitions and publishes its new state.</summary>
        public bool TryMove(
            CardInstanceId id, CardZone newZone, PlayerId? newOwnerId,
            CardZoneChangeReason reason = CardZoneChangeReason.SelfZoneMove)
        {
            if (!TryGetCard(id, out CardInstance card) || card.Zone == CardZone.InDeck || newZone == CardZone.InDeck)
                return false;
            if (!CanMove(card, newZone, newOwnerId) || !AllowsMove(id, newZone, newOwnerId, reason))
                return false;
            if (card.Zone == CardZone.InBackpack && newZone == CardZone.InHand && card.OwnerId == newOwnerId)
                return false;

            Move(card, newZone, newOwnerId, reason);
            return true;
        }

        /// <inheritdoc />
        public bool TryMoveBatch(IReadOnlyList<CardZoneMove> moves)
        {
            if (moves == null)
                throw new ArgumentNullException(nameof(moves));
            if (moves.Count == 0)
                return true;

            var ids = new HashSet<CardInstanceId>();
            var cards = new CardInstance[moves.Count];
            for (int index = 0; index < moves.Count; index++)
            {
                CardZoneMove move = moves[index];
                if (!ids.Add(move.Id) || !TryGetCard(move.Id, out CardInstance card) ||
                    card.Zone == CardZone.InDeck || move.Zone == CardZone.InDeck ||
                    !CanMove(card, move.Zone, move.OwnerId) || !AllowsMove(move.Id, move.Zone, move.OwnerId, move.Reason) ||
                    (card.Zone == CardZone.InBackpack && move.Zone == CardZone.InHand && card.OwnerId == move.OwnerId))
                    return false;

                cards[index] = card;
            }

            var changes = new CardOwnershipOrZoneChangedEvent[moves.Count];
            for (int index = 0; index < moves.Count; index++)
            {
                CardZoneMove move = moves[index];
                CardInstance card = cards[index];
                changes[index] = MoveWithoutNotification(card, move.Zone, move.OwnerId, move.Reason, card.Definition);
            }
            foreach (var change in changes)
                _bus.Publish(in change);

            return true;
        }

        /// <summary>Returns a passive item to its owner's hand when all pickup rules permit it.</summary>
        public bool TryPickupBackpack(CardInstanceId id, PlayerId activePlayer, TurnPhase phase, bool isAlive, bool isInCombat, bool isDwarf)
        {
            if (!isAlive || isInCombat || (phase != TurnPhase.StartOfTurnPrep && phase != TurnPhase.PostActionAndTradeGate))
                return false;
            if (!TryGetCard(id, out CardInstance card) || card.Zone != CardZone.InBackpack || card.OwnerId != activePlayer)
                return false;
            if (!AllowsMove(id, CardZone.InHand, activePlayer, CardZoneChangeReason.SelfZoneMove))
                return false;
            if (Cards.Count(item => item.Zone == CardZone.InHand && item.OwnerId == activePlayer) >= (isDwarf ? 6 : 5))
                return false;

            Move(card, CardZone.InHand, activePlayer, CardZoneChangeReason.SelfZoneMove);
            return true;
        }

        /// <summary>Converts a combatant into permanent equipment while preserving its physical identity.</summary>
        public bool TryTransformCombatCard(CardInstanceId id, CardDefinition equipment, PlayerId ownerId)
        {
            if (equipment == null || equipment.Category != CardCategory.Equipment ||
                !TryGetCard(id, out CardInstance card) || card.Zone != CardZone.InCombat)
                return false;

            Move(card, CardZone.Equipped, ownerId, CardZoneChangeReason.SelfZoneMove, equipment);
            return true;
        }

        internal int DoorCount => _door.Count;
        internal long DoorVersion => _door.Version;
        internal CardInstance PeekDoor(int offset) => _door.Peek(offset);
        internal void ReorderDoorTop(IReadOnlyList<CardInstance> cards) => _door.ReorderTop(cards);

        private static bool CanMove(CardInstance card, CardZone zone, PlayerId? ownerId)
        {
            if (card.Zone == zone)
                return card.OwnerId != ownerId && ownerId.HasValue &&
                    ((zone is CardZone.InHand or CardZone.InBackpack) ||
                        (zone == CardZone.Equipped && card.Definition.Category == CardCategory.ItemEnhancer));
            if (card.Definition.Category == CardCategory.Equipment && ownerId.HasValue && card.OwnerId == ownerId &&
                ((zone == CardZone.Resolving && (card.Zone is CardZone.Equipped or CardZone.InBackpack)) ||
                    (card.Zone == CardZone.Resolving && zone == CardZone.InBackpack)))
                return true; // An applicable table item's activation retains its owner and table location.
            if (!CardZoneTransitionTable.Allows(card.Zone, zone))
                return false;
            if (zone == CardZone.InBackpack && card.Definition.Category != CardCategory.Equipment)
                return false;
            if (zone == CardZone.Equipped && card.Zone == CardZone.InCombat)
                return false; // The explicit transformation API supplies the new definition.

            return (zone is not (CardZone.InHand or CardZone.Equipped or CardZone.InBackpack)) || ownerId.HasValue;
        }

        private bool TryDrawTop(CardDeckType kind, DeckState deck, CardZone zone, PlayerId? owner, out CardInstance card)
        {
            if (deck.Count == 0 && deck.DiscardCount > 0)
                Reshuffle(kind, deck);
            if (deck.Count == 0)
            {
                card = null;
                _bus.Publish(new CardDrawUnavailableEvent(kind, owner));
                return false;
            }

            card = deck.Peek(0);
            Move(card, zone, owner, CardZoneChangeReason.SelfZoneMove);
            return true;
        }

        private void Reshuffle(CardDeckType kind, DeckState deck)
        {
            CardInstance[] cards = deck.TakeDiscardForReshuffle(card =>
                AllowsMove(card.Id, CardZone.InDeck, null, CardZoneChangeReason.SelfZoneMove));
            if (cards.Length == 0)
                return;
            var changes = new CardOwnershipOrZoneChangedEvent[cards.Length];
            for (int index = 0; index < cards.Length; index++)
            {
                CardInstance card = cards[index];
                changes[index] = new CardOwnershipOrZoneChangedEvent(
                    card.Id, card.OwnerId, null, CardZone.InDiscard, CardZone.InDeck, CardZoneChangeReason.SelfZoneMove);
                card.Move(CardZone.InDeck, null, card.Definition);
                deck.AddToDeck(card);
            }

            Shuffle(kind, deck);
            foreach (var change in changes)
                _bus.Publish(in change);
        }

        private void Move(
            CardInstance card, CardZone zone, PlayerId? owner, CardZoneChangeReason reason, CardDefinition definition = null)
        {
            var change = MoveWithoutNotification(card, zone, owner, reason, definition ?? card.Definition);
            _bus.Publish(in change);
        }

        private CardOwnershipOrZoneChangedEvent MoveWithoutNotification(
            CardInstance card, CardZone zone, PlayerId? owner, CardZoneChangeReason reason, CardDefinition definition)
        {
            DeckState deck = GetDeck(card.DeckType);
            if (card.Zone == CardZone.InDeck)
                deck.RemoveTop();
            if (card.Zone == CardZone.InDiscard)
                deck.RemoveFromDiscard(card);
            if (zone is CardZone.InDiscard or CardZone.ExiledFromMatch)
                owner = null;

            var change = new CardOwnershipOrZoneChangedEvent(card.Id, card.OwnerId, owner, card.Zone, zone, reason);
            card.Move(zone, owner, definition);
            if (zone == CardZone.InDiscard)
                deck.AddToDiscard(card);
            return change;
        }

        private void Shuffle(CardDeckType kind, DeckState deck)
        {
            ulong stream = ((ulong)kind << 32) | (uint)deck.ShuffleCounter;
            ulong seed = unchecked(_matchSeed + 0x9e3779b97f4a7c15UL * (stream + 1));
            seed = unchecked((seed ^ (seed >> 30)) * 0xbf58476d1ce4e5b9UL);
            seed = unchecked((seed ^ (seed >> 27)) * 0x94d049bb133111ebUL);
            deck.Shuffle(new SeededRng(seed ^ (seed >> 31)));
        }

        private DeckState GetDeck(CardDeckType kind)
        {
            switch (kind)
            {
                case CardDeckType.Door: return _door;
                case CardDeckType.Treasure: return _treasure;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }

}
