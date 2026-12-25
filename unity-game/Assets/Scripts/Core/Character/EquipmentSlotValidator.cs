using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Validates physical slots independently of deck mutation.</summary>
    public static class EquipmentSlotValidator
    {
        /// <summary>Checks one complete loadout for slot and active Big item limits, respecting cursed hand modifiers.</summary>
        public static bool Allows(IReadOnlyList<CardInstance> active, bool isDwarf, Func<CardInstanceId, bool> isCursed, int bigItemLimit = 1)
        {
            var defs = active.Select(c => c.Definition).ToArray();
            return FitsSingleSlot(defs, CardSlot.Head) && FitsSingleSlot(defs, CardSlot.Armor) &&
                FitsSingleSlot(defs, CardSlot.Footwear) && FitsOverlay(defs, CardOverlaySlot.OverHead, CardSlot.Head) &&
                FitsOverlay(defs, CardOverlaySlot.OverArmor, CardSlot.Armor) &&
                UsedHands(defs) <= HandCapacity(active, isCursed) && (isDwarf || CountBigItems(defs) <= bigItemLimit);
        }

        /// <summary>Returns the hand capacity after active, non-cursed modifiers.</summary>
        public static int HandCapacity(IEnumerable<CardInstance> active, Func<CardInstanceId, bool> isCursed) =>
            Math.Max(0, 2 + active.Where(card => isCursed?.Invoke(card.Id) != true).Sum(card => card.Definition.HandSlotDelta));

        /// <summary>Checks one complete loadout for slot and active Big item limits.</summary>
        public static bool Allows(IReadOnlyList<CardDefinition> active, bool isDwarf, int bigItemLimit = 1) =>
            FitsSingleSlot(active, CardSlot.Head) && FitsSingleSlot(active, CardSlot.Armor) &&
            FitsSingleSlot(active, CardSlot.Footwear) && FitsOverlay(active, CardOverlaySlot.OverHead, CardSlot.Head) &&
            FitsOverlay(active, CardOverlaySlot.OverArmor, CardSlot.Armor) &&
            UsedHands(active) <= HandCapacity(active) && (isDwarf || CountBigItems(active) <= bigItemLimit);

        /// <summary>Returns the number of hands occupied by active equipment.</summary>
        public static int UsedHands(IEnumerable<CardDefinition> active) => active.Sum(HandCost);

        /// <summary>Returns the hand capacity after active modifiers.</summary>
        public static int HandCapacity(IEnumerable<CardDefinition> active) =>
            Math.Max(0, 2 + active.Sum(card => card.HandSlotDelta));

        /// <summary>Counts active Big items that use the Big item allowance.</summary>
        public static int CountBigItems(IEnumerable<CardDefinition> active) => active.Count(UsesBigSlot);

        internal static bool UsesBigSlot(CardDefinition card) => card.IsBig && card.CountsTowardBigLimit;

        internal static int HandCost(CardDefinition card) => card.Slot switch
        {
            CardSlot.Hand1 => 1,
            CardSlot.Hand2 => 2,
            _ => 0
        };

        internal static bool CanStandAloneOverlay(CardDefinition card) =>
            card.CardId == "db_knight_light" && card.OverlaySlot == CardOverlaySlot.OverHead;

        private static bool FitsSingleSlot(IEnumerable<CardDefinition> active, CardSlot slot) =>
            active.Count(card => card.Slot == slot && card.OverlaySlot == CardOverlaySlot.None) <= 1;

        private static bool FitsOverlay(IReadOnlyList<CardDefinition> active, CardOverlaySlot overlay, CardSlot slot)
        {
            int count = active.Count(card => card.OverlaySlot == overlay);
            return count == 0 || (count == 1 &&
                (active.Any(card => card.OverlaySlot == overlay && CanStandAloneOverlay(card)) ||
                 active.Any(card => card.Slot == slot && card.OverlaySlot == CardOverlaySlot.None)));
        }
    }
}
