namespace Munchkin.Foundation.Contracts
{
    /// <summary>Public table-card eligibility shared by curse selection UI and authority.</summary>
    public static class CurseTargetRules
    {
        private static string Key(CardDefinition curse) => curse.SpecialHandlerId == "curse_cursed_thingy" ? "db_cursed_thingy" : curse.CardId;

        public static bool RequiresCardTarget(CardDefinition curse) => curse != null && Key(curse) is
            "base_lose_headgear" or "base_lose_armor" or "base_lose_footgear" or "db_big_feet" or
            "base_lose_a_big_item" or "db_lose_a_big_item" or "base_lose_a_small_item" or "db_lose_a_small_item" or
            "base_truly_obnoxious_curse" or "base_lose_your_class" or "base_lose_your_race" or
            "base_change_class" or "base_change_race" or "db_cursed_thingy" or "base_income_tax";

        public static bool Matches(CardDefinition curse, CardDefinition candidate, CardZone zone, bool cursed = false)
        {
            if (curse == null || candidate == null || !RequiresCardTarget(curse)) return false;
            bool equipped = zone == CardZone.Equipped;
            bool tableItem = candidate.Category == CardCategory.Equipment &&
                (equipped || zone == CardZone.InBackpack);
            return Key(curse) switch
            {
                "base_lose_headgear" => tableItem && equipped && candidate.Slot == CardSlot.Head,
                "base_lose_armor" => tableItem && equipped && candidate.Slot == CardSlot.Armor,
                "base_lose_footgear" or "db_big_feet" => tableItem && equipped && candidate.Slot == CardSlot.Footwear,
                "base_lose_a_big_item" or "db_lose_a_big_item" => tableItem && candidate.IsBig,
                "base_lose_a_small_item" or "db_lose_a_small_item" => tableItem && !candidate.IsBig,
                "base_truly_obnoxious_curse" => tableItem && equipped,
                "base_lose_your_class" or "base_change_class" => equipped && candidate.Category == CardCategory.Class,
                "base_lose_your_race" or "base_change_race" => equipped && candidate.Category == CardCategory.Race,
                "db_cursed_thingy" => tableItem && equipped && !cursed,
                "base_income_tax" => tableItem && (candidate.GoldValue ?? 0) > 0,
                _ => false
            };
        }
    }
}
