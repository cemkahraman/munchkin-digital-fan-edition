using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Cards
{
    internal sealed class DeckState
    {
        private readonly List<CardInstance> _deck = new List<CardInstance>();
        private readonly List<CardInstance> _discard = new List<CardInstance>();

        public int Count => _deck.Count;
        public int DiscardCount => _discard.Count;
        public int ShuffleCounter { get; private set; }
        public long Version { get; private set; }

        public void Restore(IReadOnlyList<CardInstance> topFirst, IReadOnlyList<CardInstance> discardTopFirst,
            int shuffleCounter)
        {
            _deck.Clear();
            _discard.Clear();
            for (int i = topFirst.Count - 1; i >= 0; i--)
                _deck.Add(topFirst[i]);
            for (int i = discardTopFirst.Count - 1; i >= 0; i--)
                _discard.Add(discardTopFirst[i]);
            ShuffleCounter = shuffleCounter;
            Version++;
        }

        public void AddToDeck(CardInstance card)
        {
            _deck.Add(card);
            Version++;
        }

        public CardInstance Peek(int offset) => _deck[_deck.Count - 1 - offset];

        public void RemoveTop()
        {
            _deck.RemoveAt(_deck.Count - 1);
            Version++;
        }

        public void AddToDiscard(CardInstance card) => _discard.Add(card);

        public bool RemoveFromDiscard(CardInstance card) => _discard.Remove(card);

        public CardInstance[] CopyDiscard()
        {
            var cards = _discard.ToArray();
            Array.Reverse(cards);
            return cards;
        }

        public CardInstance[] TakeDiscardForReshuffle(Predicate<CardInstance> eligible)
        {
            CardInstance[] cards = _discard.Where(card => eligible(card)).ToArray();
            if (cards.Length == 0)
                return cards;
            ShuffleCounter = checked(ShuffleCounter + 1);
            var selected = new HashSet<CardInstance>(cards);
            _discard.RemoveAll(selected.Contains);
            return cards;
        }

        public void Shuffle(SeededRng rng)
        {
            for (int index = _deck.Count - 1; index > 0; index--)
            {
                int other = rng.NextInt(index + 1);
                CardInstance card = _deck[index];
                _deck[index] = _deck[other];
                _deck[other] = card;
            }

            Version++;
        }

        public void ReorderTop(IReadOnlyList<CardInstance> cards)
        {
            for (int offset = 0; offset < cards.Count; offset++)
                _deck[_deck.Count - 1 - offset] = cards[offset];
            Version++;
        }
    }
}
