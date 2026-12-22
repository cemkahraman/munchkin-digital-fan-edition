using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Munchkin.Foundation.Data
{
    internal sealed class CatalogManifestDto
    {
        public CatalogManifestDto() { }

        [JsonProperty("schema_version", Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty("catalog_name", Required = Required.Always)]
        public string CatalogName { get; set; }

        [JsonProperty("total_copies", Required = Required.Always)]
        public int TotalCopies { get; set; }

        [JsonProperty("expansions", Required = Required.Always)]
        public CatalogExpansionDto[] Expansions { get; set; }

        [JsonProperty("files", Required = Required.Always)]
        public CatalogFileDto[] Files { get; set; }
    }

    internal sealed class CatalogExpansionDto
    {
        public CatalogExpansionDto() { }

        [JsonProperty("expansion_id", Required = Required.Always)]
        public string ExpansionId { get; set; }

        [JsonProperty("title_tr", Required = Required.Always)]
        public string TitleTr { get; set; }

        [JsonProperty("default_enabled", Required = Required.Always)]
        public bool DefaultEnabled { get; set; }

        [JsonProperty("required", Required = Required.Always)]
        public bool IsRequired { get; set; }

        [JsonProperty("total_copies", Required = Required.Always)]
        public int TotalCopies { get; set; }
    }

    internal sealed class CatalogFileDto
    {
        public CatalogFileDto() { }

        [JsonProperty("file", Required = Required.Always)]
        public string File { get; set; }

        [JsonProperty("expansion_id", Required = Required.Always)]
        public string ExpansionId { get; set; }

        [JsonProperty("deck_type", Required = Required.Always)]
        public string DeckType { get; set; }

        [JsonProperty("unique_definitions", Required = Required.Always)]
        public int UniqueDefinitions { get; set; }

        [JsonProperty("total_copies", Required = Required.Always)]
        public int TotalCopies { get; set; }

        [JsonProperty("sha256", Required = Required.Always)]
        public string Sha256 { get; set; }
    }

    internal sealed class CardDeckFileDto
    {
        public CardDeckFileDto() { }

        [JsonProperty("schema_version", Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty("expansion_id", Required = Required.Always)]
        public string ExpansionId { get; set; }

        [JsonProperty("deck_type", Required = Required.Always)]
        public string DeckType { get; set; }

        [JsonProperty("unique_definitions", Required = Required.Always)]
        public int UniqueDefinitions { get; set; }

        [JsonProperty("total_copies", Required = Required.Always)]
        public int TotalCopies { get; set; }

        [JsonProperty("cards", Required = Required.Always)]
        public CardDefinitionDto[] Cards { get; set; }
    }

    internal sealed class CardDefinitionDto
    {
        public CardDefinitionDto() { }

        [JsonProperty("card_id", Required = Required.Always)]
        public string CardId { get; set; }

        [JsonProperty("expansion_id", Required = Required.Always)]
        public string ExpansionId { get; set; }

        [JsonProperty("deck_type", Required = Required.Always)]
        public string DeckType { get; set; }

        [JsonProperty("category", Required = Required.Always)]
        public string Category { get; set; }

        [JsonProperty("title_tr", Required = Required.Always)]
        public string TitleTr { get; set; }

        [JsonProperty("english_title", Required = Required.Always)]
        public string EnglishTitle { get; set; }

        [JsonProperty("description_tr", Required = Required.Always)]
        public string DescriptionTr { get; set; }

        [JsonProperty("source_csv_ids", Required = Required.Always)]
        public string[] SourceCsvIds { get; set; }

        [JsonProperty("copy_count", Required = Required.Always)]
        public int CopyCount { get; set; }

        [JsonProperty("art_asset_id", Required = Required.Always)]
        public string ArtAssetId { get; set; }

        [JsonProperty("art_asset_variants", Required = Required.Always)]
        public string[] ArtAssetVariants { get; set; }

        [JsonProperty("timing_window", Required = Required.Always)]
        public string TimingWindow { get; set; }

        [JsonProperty("gold_value", Required = Required.AllowNull)]
        public int? GoldValue { get; set; }

        [JsonProperty("slot", Required = Required.Always)]
        public string Slot { get; set; }

        [JsonProperty("overlay_slot", Required = Required.Always)]
        public string OverlaySlot { get; set; }

        [JsonProperty("hand_slot_delta", Required = Required.Always)]
        public int HandSlotDelta { get; set; }

        [JsonProperty("is_big", Required = Required.Always)]
        public bool IsBig { get; set; }

        [JsonProperty("counts_toward_big_limit", Required = Required.Always)]
        public bool CountsTowardBigLimit { get; set; }

        [JsonProperty("usable_from_backpack", Required = Required.Always)]
        public bool UsableFromBackpack { get; set; }

        [JsonProperty("bonus", Required = Required.Always)]
        public BonusDto Bonus { get; set; }

        [JsonProperty("restrictions", Required = Required.Always)]
        public RestrictionsDto Restrictions { get; set; }

        [JsonProperty("monster_data", Required = Required.AllowNull)]
        public MonsterDataDto MonsterData { get; set; }

        [JsonProperty("enhancer_data", Required = Required.AllowNull)]
        public EnhancerDataDto EnhancerData { get; set; }

        [JsonProperty("tags", Required = Required.Always)]
        public TagsDto Tags { get; set; }

        [JsonProperty("special_handler_id", Required = Required.AllowNull)]
        public string SpecialHandlerId { get; set; }

        [JsonProperty("effects", Required = Required.Always)]
        public EffectDto[] Effects { get; set; }
    }

    internal sealed class BonusDto
    {
        public BonusDto() { }

        [JsonProperty("base_bonus", Required = Required.Always)]
        public int BaseBonus { get; set; }

        [JsonProperty("bonus_combine_mode", Required = Required.Always)]
        public string BonusCombineMode { get; set; }

        [JsonProperty("conditional_bonuses", Required = Required.Always)]
        public ConditionalBonusDto[] ConditionalBonuses { get; set; }
    }

    internal sealed class ConditionalBonusDto
    {
        public ConditionalBonusDto() { }

        [JsonProperty("condition_type", Required = Required.Always)]
        public string ConditionType { get; set; }

        [JsonProperty("condition_value", Required = Required.Always)]
        public string ConditionValue { get; set; }

        [JsonProperty("delta", Required = Required.Always)]
        public int Delta { get; set; }

        [JsonProperty("notes", Required = Required.Always)]
        public string Notes { get; set; }
    }

    internal sealed class RestrictionsDto
    {
        public RestrictionsDto() { }

        [JsonProperty("allowed_classes", Required = Required.Always)]
        public string[] AllowedClasses { get; set; }

        [JsonProperty("forbidden_classes", Required = Required.Always)]
        public string[] ForbiddenClasses { get; set; }

        [JsonProperty("allowed_races", Required = Required.Always)]
        public string[] AllowedRaces { get; set; }

        [JsonProperty("forbidden_races", Required = Required.Always)]
        public string[] ForbiddenRaces { get; set; }

        [JsonProperty("required_gender", Required = Required.AllowNull)]
        public string RequiredGender { get; set; }
    }

    internal sealed class MonsterDataDto
    {
        public MonsterDataDto() { }

        [JsonProperty("monster_level", Required = Required.Always)]
        public int MonsterLevel { get; set; }

        [JsonProperty("treasures_reward", Required = Required.Always)]
        public int TreasuresReward { get; set; }

        [JsonProperty("levels_reward", Required = Required.Always)]
        public int LevelsReward { get; set; }

        [JsonProperty("escape_modifier", Required = Required.Always)]
        public int EscapeModifier { get; set; }

        [JsonProperty("cannot_run_away", Required = Required.Always)]
        public bool CannotRunAway { get; set; }

        [JsonProperty("will_not_pursue_level_lte", Required = Required.AllowNull)]
        public int? WillNotPursueLevelLte { get; set; }

        [JsonProperty("bad_stuff_tr", Required = Required.Always)]
        public string BadStuffTr { get; set; }

        [JsonProperty("no_corpse_looting", Required = Required.Always)]
        public bool NoCorpseLooting { get; set; }

        [JsonProperty("transform_to_item", Required = Required.AllowNull)]
        public MonsterTransformationDto TransformToItem { get; set; }
    }

    internal sealed class MonsterTransformationDto
    {
        public MonsterTransformationDto() { }

        [JsonProperty("title_tr", Required = Required.Always)]
        public string TitleTr { get; set; }

        [JsonProperty("slot", Required = Required.Always)]
        public string Slot { get; set; }

        [JsonProperty("base_bonus", Required = Required.Always)]
        public int BaseBonus { get; set; }

        [JsonProperty("gold_value", Required = Required.Always)]
        public int GoldValue { get; set; }

        [JsonProperty("is_big", Required = Required.Always)]
        public bool IsBig { get; set; }
    }

    internal sealed class EnhancerDataDto
    {
        public EnhancerDataDto() { }

        [JsonProperty("monster_level_delta", Required = Required.Always)]
        public int MonsterLevelDelta { get; set; }

        [JsonProperty("treasure_delta", Required = Required.Always)]
        public int TreasureDelta { get; set; }

        [JsonProperty("item_bonus_delta", Required = Required.Always)]
        public int ItemBonusDelta { get; set; }

        [JsonProperty("adds_undead_tag", Required = Required.Always)]
        public bool AddsUndeadTag { get; set; }

        [JsonProperty("requires_non_undead", Required = Required.Always)]
        public bool RequiresNonUndead { get; set; }

        [JsonProperty("mutually_exclusive_with", Required = Required.Always)]
        public string[] MutuallyExclusiveWith { get; set; }
    }

    internal sealed class TagsDto
    {
        public TagsDto() { }

        [JsonProperty("is_undead", Required = Required.Always)]
        public bool IsUndead { get; set; }

        [JsonProperty("is_potion", Required = Required.Always)]
        public bool IsPotion { get; set; }

        [JsonProperty("is_fire", Required = Required.Always)]
        public bool IsFire { get; set; }

        [JsonProperty("is_clothing_or_armor", Required = Required.Always)]
        public bool IsClothingOrArmor { get; set; }

        [JsonProperty("no_corpse_looting", Required = Required.Always)]
        public bool NoCorpseLooting { get; set; }
    }

    internal sealed class EffectDto
    {
        public EffectDto() { }

        [JsonProperty("trigger", Required = Required.Always)]
        public string Trigger { get; set; }

        [JsonProperty("target", Required = Required.Always)]
        public string Target { get; set; }

        [JsonProperty("action", Required = Required.Always)]
        public string Action { get; set; }

        [JsonProperty("value", Required = Required.AllowNull)]
        public JToken Value { get; set; }

        [JsonProperty("notes", Required = Required.Always)]
        public string Notes { get; set; }
    }
}
