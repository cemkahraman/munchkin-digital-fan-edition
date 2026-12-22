using System;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Combines active equipment with its attachments and the printed Hireling bonus.</summary>
    public sealed class TotalGearBonusCalculator
    {
        private readonly CardDeckEngine _deck;
        private readonly HirelingController _hirelings;
        private readonly CheatAttachmentService _cheats;
        private readonly ItemEnhancerTracker _enhancers;
        private readonly Func<CardInstanceId, bool> _hasCursedThingy;

        public TotalGearBonusCalculator(CardDeckEngine deck, HirelingController hirelings, CheatAttachmentService cheats,
            ItemEnhancerTracker enhancers = null, Func<CardInstanceId, bool> hasCursedThingy = null)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _hirelings = hirelings ?? throw new ArgumentNullException(nameof(hirelings));
            _cheats = cheats ?? throw new ArgumentNullException(nameof(cheats));
            _enhancers = enhancers;
            _hasCursedThingy = hasCursedThingy;
        }

        /// <summary>Computes the unclamped equipment bonus without double-counting attached cards.</summary>
        public int Calculate(PlayerId player, in CardBonusIdentity identity)
        {
            int total = _hirelings.GetBaseBonus(player);
            var cards = _deck.Cards;
            for (int index = 0; index < cards.Count; index++)
            {
                CardInstance card = cards[index];
                if (card.OwnerId != player || card.Zone != CardZone.Equipped)
                    continue;
                if (card.Definition.CardId == "db_crawling_hand")
                {
                    total += 3;
                    continue;
                }
                if (card.Definition.Category != CardCategory.Equipment &&
                    card.Definition.CardId != "base_really_impressive_title")
                    continue;

                bool ignoreRestrictions = _hirelings.IsCarried(card.Id) || _cheats.IsCheated(card.Id);
                total += CardBonusCalculator.Calculate(card.Definition, in identity, ignoreRestrictions,
                    _hasCursedThingy?.Invoke(card.Id) == true, _enhancers?.GetAttachedBonus(card.Id) ?? 0);
            }

            return total;
        }
    }
}
