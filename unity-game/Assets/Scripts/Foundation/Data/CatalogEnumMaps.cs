using System;
using System.Collections.Generic;
using System.IO;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Data
{
    internal static class CatalogEnumMaps
    {
        internal static readonly IReadOnlyDictionary<string, CardDeckType> CardDeckTypeValues =
            new Dictionary<string, CardDeckType>(StringComparer.Ordinal)
            {
                ["door"] = CardDeckType.Door,
                ["treasure"] = CardDeckType.Treasure,
            };

        internal static readonly IReadOnlyDictionary<string, CardCategory> CardCategoryValues =
            new Dictionary<string, CardCategory>(StringComparer.Ordinal)
            {
                ["equipment"] = CardCategory.Equipment,
                ["item_enhancer"] = CardCategory.ItemEnhancer,
                ["one_shot"] = CardCategory.OneShot,
                ["go_up_level"] = CardCategory.GoUpLevel,
                ["special"] = CardCategory.Special,
                ["monster"] = CardCategory.Monster,
                ["curse"] = CardCategory.Curse,
                ["class"] = CardCategory.Class,
                ["race"] = CardCategory.Race,
                ["enhancer"] = CardCategory.Enhancer,
            };

        internal static readonly IReadOnlyDictionary<string, CardTimingWindow> CardTimingWindowValues =
            new Dictionary<string, CardTimingWindow>(StringComparer.Ordinal)
            {
                ["own_turn"] = CardTimingWindow.OwnTurn,
                ["any_combat"] = CardTimingWindow.AnyCombat,
                ["post_combat_window"] = CardTimingWindow.PostCombatWindow,
                ["after_escape_roll"] = CardTimingWindow.AfterEscapeRoll,
                ["anytime"] = CardTimingWindow.Anytime,
                ["anytime_curse_cancel"] = CardTimingWindow.AnytimeCurseCancel,
                ["anytime_exile_cancel"] = CardTimingWindow.AnytimeExileCancel,
                ["immediate_on_draw"] = CardTimingWindow.ImmediateOnDraw,
                ["immediate_on_draw_or_own_turn"] = CardTimingWindow.ImmediateOnDrawOrOwnTurn,
            };

        internal static readonly IReadOnlyDictionary<string, CardSlot> CardSlotValues =
            new Dictionary<string, CardSlot>(StringComparer.Ordinal)
            {
                ["none"] = CardSlot.None,
                ["head"] = CardSlot.Head,
                ["armor"] = CardSlot.Armor,
                ["footwear"] = CardSlot.Footwear,
                ["hand_0"] = CardSlot.Hand0,
                ["hand_1"] = CardSlot.Hand1,
                ["hand_2"] = CardSlot.Hand2,
            };

        internal static readonly IReadOnlyDictionary<string, CardOverlaySlot> CardOverlaySlotValues =
            new Dictionary<string, CardOverlaySlot>(StringComparer.Ordinal)
            {
                ["none"] = CardOverlaySlot.None,
                ["over_head"] = CardOverlaySlot.OverHead,
                ["over_armor"] = CardOverlaySlot.OverArmor,
            };

        internal static readonly IReadOnlyDictionary<string, BonusCombineMode> BonusCombineModeValues =
            new Dictionary<string, BonusCombineMode>(StringComparer.Ordinal)
            {
                ["sum"] = BonusCombineMode.Sum,
                ["max"] = BonusCombineMode.Max,
            };

        internal static T Read<T>(IReadOnlyDictionary<string, T> values, string key, string field)
        {
            if (key != null && values.TryGetValue(key, out T value))
                return value;
            throw new InvalidDataException($"Invalid {field}: '{key}'.");
        }

        internal static string ReadGender(string key)
        {
            if (key == null || string.Equals(key, "male", StringComparison.Ordinal) ||
                string.Equals(key, "female", StringComparison.Ordinal))
                return key;
            throw new InvalidDataException($"Invalid required_gender: '{key}'.");
        }
    }
}
