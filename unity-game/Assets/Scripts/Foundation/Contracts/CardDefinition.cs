using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    public enum CardDeckType { Door, Treasure }
    public enum CardCategory { Equipment, ItemEnhancer, OneShot, GoUpLevel, Special, Monster, Curse, Class, Race, Enhancer }
    public enum CardTimingWindow
    {
        OwnTurn, AnyCombat, PostCombatWindow, AfterEscapeRoll, Anytime,
        AnytimeCurseCancel, AnytimeExileCancel, ImmediateOnDraw, ImmediateOnDrawOrOwnTurn
    }

    public enum CardSlot { None, Head, Armor, Footwear, Hand0, Hand1, Hand2 }
    public enum CardOverlaySlot { None, OverHead, OverArmor }
    public enum BonusCombineMode { Sum, Max }

    /// <summary>The immutable catalog data shared by every physical copy of a card.</summary>
    public sealed class CardDefinition
    {
        /// <summary>Creates a definition and snapshots its collection fields.</summary>
        public CardDefinition(
            string cardId, string expansionId, CardDeckType deckType, CardCategory category,
            int copyCount = 1, string artAssetId = null, IReadOnlyList<string> artAssetVariants = null,
            CardTimingWindow timingWindow = CardTimingWindow.OwnTurn, string specialHandlerId = null,
            CardBonus bonus = null, CardRestrictions restrictions = null, CardEnhancerData enhancerData = null,
            IReadOnlyList<CardEffect> effects = null, int? goldValue = null, string titleTr = null,
            string englishTitle = null, string descriptionTr = null, IReadOnlyList<string> sourceCsvIds = null,
            CardSlot slot = CardSlot.None, CardOverlaySlot overlaySlot = CardOverlaySlot.None,
            int handSlotDelta = 0, bool isBig = false, bool countsTowardBigLimit = true,
            bool usableFromBackpack = false, CardMonsterData monsterData = null, CardTags tags = default)
        {
            CardId = cardId ?? throw new ArgumentNullException(nameof(cardId));
            ExpansionId = expansionId ?? throw new ArgumentNullException(nameof(expansionId));
            if (copyCount < 1)
                throw new ArgumentOutOfRangeException(nameof(copyCount));

            DeckType = deckType;
            Category = category;
            CopyCount = copyCount;
            ArtAssetId = artAssetId;
            ArtAssetVariants = CatalogCollections.Snapshot(artAssetVariants);
            TimingWindow = timingWindow;
            SpecialHandlerId = specialHandlerId;
            Bonus = bonus ?? CardBonus.Empty;
            Restrictions = restrictions ?? CardRestrictions.Empty;
            EnhancerData = enhancerData;
            Effects = CatalogCollections.Snapshot(effects);
            GoldValue = goldValue;
            TitleTr = titleTr;
            EnglishTitle = englishTitle;
            DescriptionTr = descriptionTr;
            SourceCsvIds = CatalogCollections.Snapshot(sourceCsvIds);
            Slot = slot;
            OverlaySlot = overlaySlot;
            HandSlotDelta = handSlotDelta;
            IsBig = isBig;
            CountsTowardBigLimit = countsTowardBigLimit;
            UsableFromBackpack = usableFromBackpack;
            MonsterData = monsterData;
            Tags = tags;
        }

        public string CardId { get; }
        public string ExpansionId { get; }
        public CardDeckType DeckType { get; }
        public CardCategory Category { get; }
        public int CopyCount { get; }
        public string ArtAssetId { get; }
        public IReadOnlyList<string> ArtAssetVariants { get; }
        public CardTimingWindow TimingWindow { get; }
        public string SpecialHandlerId { get; }
        public CardBonus Bonus { get; }
        public CardRestrictions Restrictions { get; }
        public CardEnhancerData EnhancerData { get; }
        public IReadOnlyList<CardEffect> Effects { get; }
        public int? GoldValue { get; }
        public string TitleTr { get; }
        public string EnglishTitle { get; }
        public string DescriptionTr { get; }
        public IReadOnlyList<string> SourceCsvIds { get; }
        public CardSlot Slot { get; }
        public CardOverlaySlot OverlaySlot { get; }
        public int HandSlotDelta { get; }
        public bool IsBig { get; }
        public bool CountsTowardBigLimit { get; }
        public bool UsableFromBackpack { get; }
        public CardMonsterData MonsterData { get; }
        public CardTags Tags { get; }

        private static readonly HashSet<string> PitbullPoleOrStaffIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "base_eleven_foot_pole",
            "base_gentlemens_club",
            "base_staff_of_napalm",
            "base_wand_of_dowsing",
            "base_rat_on_a_stick",
            "db_barbecue_fork",
            "base_swiss_army_polearm",
            "base_hammer_of_kneecapping",
            "db_blessed_mallet_of_st_eeeeeeuuuuuuuuw"
        };

        public static bool IsPitbullPoleOrStaff(string cardId) =>
            !string.IsNullOrEmpty(cardId) && PitbullPoleOrStaffIds.Contains(cardId);
    }

    public sealed class CardBonus
    {
        internal static readonly CardBonus Empty = new CardBonus();

        public CardBonus(int baseBonus = 0, BonusCombineMode combineMode = BonusCombineMode.Sum,
            IReadOnlyList<CardConditionalBonus> conditionalBonuses = null)
        {
            BaseBonus = baseBonus;
            CombineMode = combineMode;
            ConditionalBonuses = CatalogCollections.Snapshot(conditionalBonuses);
        }

        public int BaseBonus { get; }
        public BonusCombineMode CombineMode { get; }
        public IReadOnlyList<CardConditionalBonus> ConditionalBonuses { get; }
    }

    public readonly struct CardConditionalBonus
    {
        public CardConditionalBonus(string conditionType, string conditionValue, int delta, string notes = null)
        {
            ConditionType = conditionType;
            ConditionValue = conditionValue;
            Delta = delta;
            Notes = notes;
        }

        public string ConditionType { get; }
        public string ConditionValue { get; }
        public int Delta { get; }
        public string Notes { get; }
    }

    public sealed class CardRestrictions
    {
        internal static readonly CardRestrictions Empty = new CardRestrictions();

        public CardRestrictions(IEnumerable<string> allowedClasses = null, IEnumerable<string> forbiddenClasses = null,
            IEnumerable<string> allowedRaces = null, IEnumerable<string> forbiddenRaces = null, string requiredGender = null)
        {
            AllowedClasses = new OrdinalStringSet(allowedClasses ?? Array.Empty<string>());
            ForbiddenClasses = new OrdinalStringSet(forbiddenClasses ?? Array.Empty<string>());
            AllowedRaces = new OrdinalStringSet(allowedRaces ?? Array.Empty<string>());
            ForbiddenRaces = new OrdinalStringSet(forbiddenRaces ?? Array.Empty<string>());
            RequiredGender = requiredGender;
        }

        public OrdinalStringSet AllowedClasses { get; }
        public OrdinalStringSet ForbiddenClasses { get; }
        public OrdinalStringSet AllowedRaces { get; }
        public OrdinalStringSet ForbiddenRaces { get; }
        public string RequiredGender { get; }
    }

    public sealed class CardEnhancerData
    {
        public CardEnhancerData(int monsterLevelDelta = 0, int treasureDelta = 0, int itemBonusDelta = 0,
            bool addsUndeadTag = false, bool requiresNonUndead = false, IReadOnlyList<string> mutuallyExclusiveWith = null)
        {
            MonsterLevelDelta = monsterLevelDelta;
            TreasureDelta = treasureDelta;
            ItemBonusDelta = itemBonusDelta;
            AddsUndeadTag = addsUndeadTag;
            RequiresNonUndead = requiresNonUndead;
            MutuallyExclusiveWith = CatalogCollections.Snapshot(mutuallyExclusiveWith);
        }

        public int MonsterLevelDelta { get; }
        public int TreasureDelta { get; }
        public int ItemBonusDelta { get; }
        public bool AddsUndeadTag { get; }
        public bool RequiresNonUndead { get; }
        public IReadOnlyList<string> MutuallyExclusiveWith { get; }
    }

    public readonly struct CardEffect
    {
        public CardEffect(string trigger, string target, string action, EffectValue value, string notes = null)
        {
            Trigger = trigger;
            Target = target;
            Action = action;
            Value = value;
            Notes = notes;
        }

        public string Trigger { get; }
        public string Target { get; }
        public string Action { get; }
        public EffectValue Value { get; }
        public string Notes { get; }
    }

    public sealed class CardMonsterData
    {
        public CardMonsterData(int monsterLevel, int treasuresReward, int levelsReward, int escapeModifier,
            bool cannotRunAway, int? willNotPursueLevelLte, string badStuffTr, bool noCorpseLooting,
            CardMonsterTransformation transformToItem)
        {
            MonsterLevel = monsterLevel;
            TreasuresReward = treasuresReward;
            LevelsReward = levelsReward;
            EscapeModifier = escapeModifier;
            CannotRunAway = cannotRunAway;
            WillNotPursueLevelLte = willNotPursueLevelLte;
            BadStuffTr = badStuffTr;
            NoCorpseLooting = noCorpseLooting;
            TransformToItem = transformToItem;
        }

        public int MonsterLevel { get; }
        public int TreasuresReward { get; }
        public int LevelsReward { get; }
        public int EscapeModifier { get; }
        public bool CannotRunAway { get; }
        public int? WillNotPursueLevelLte { get; }
        public string BadStuffTr { get; }
        public bool NoCorpseLooting { get; }
        public CardMonsterTransformation TransformToItem { get; }
    }

    public sealed class CardMonsterTransformation
    {
        public CardMonsterTransformation(string titleTr, CardSlot slot, int baseBonus, int goldValue, bool isBig)
        {
            TitleTr = titleTr;
            Slot = slot;
            BaseBonus = baseBonus;
            GoldValue = goldValue;
            IsBig = isBig;
        }

        public string TitleTr { get; }
        public CardSlot Slot { get; }
        public int BaseBonus { get; }
        public int GoldValue { get; }
        public bool IsBig { get; }
    }

    public readonly struct CardTags
    {
        public CardTags(bool isUndead, bool isPotion, bool isFire, bool isClothingOrArmor, bool noCorpseLooting)
        {
            IsUndead = isUndead;
            IsPotion = isPotion;
            IsFire = isFire;
            IsClothingOrArmor = isClothingOrArmor;
            NoCorpseLooting = noCorpseLooting;
        }

        public bool IsUndead { get; }
        public bool IsPotion { get; }
        public bool IsFire { get; }
        public bool IsClothingOrArmor { get; }
        public bool NoCorpseLooting { get; }
    }

    internal static class CatalogCollections
    {
        public static IReadOnlyList<T> Snapshot<T>(IReadOnlyList<T> values) =>
            values == null ? Array.Empty<T>() : (IReadOnlyList<T>)Array.AsReadOnly(values.ToArray());
    }
}
