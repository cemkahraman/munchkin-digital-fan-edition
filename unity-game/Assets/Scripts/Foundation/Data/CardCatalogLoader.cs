using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Munchkin.Foundation.Data
{
    /// <summary>Loads immutable card definitions from a validated modular catalog.</summary>
    public sealed class CardCatalogLoader : ICardCatalogLoader
    {
        private const string ManifestFile = "catalog_manifest.json";
        private const string BaseExpansion = "base_game";
        private const int SchemaVersion = 1;
        private static readonly char[] ArtPathCharacters = { '/', '\\', ':', '\0' };
        private readonly ICatalogFileProvider _files;
        private readonly Action<string> _warn;

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Double,
            Culture = CultureInfo.InvariantCulture,
            MaxDepth = 32,
            CheckAdditionalContent = true,
        };

        /// <summary>Uses a cards-scoped file provider and an optional validation warning sink.</summary>
        public CardCatalogLoader(ICatalogFileProvider files, Action<string> warn = null)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _warn = warn ?? (message => System.Diagnostics.Trace.TraceWarning(message));
        }

        /// <inheritdoc />
        public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> enabledExpansionIds, bool verifyManifestHashes)
        {
            if (enabledExpansionIds == null)
                throw new ArgumentNullException(nameof(enabledExpansionIds));

            var manifest = ReadDocument<CatalogManifestDto>(ReadFile(ManifestFile), ManifestFile);
            var expansions = ValidateManifest(manifest);
            var selected = new HashSet<string>(enabledExpansionIds, StringComparer.Ordinal);
            if (selected.Any(id => id == null || !expansions.ContainsKey(id)))
                throw new InvalidDataException("The requested card expansion is not declared in the catalog manifest.");

            selected.UnionWith(manifest.Expansions.Where(expansion => expansion.IsRequired).Select(expansion => expansion.ExpansionId));
            var definitions = new Dictionary<string, CardDefinition>(StringComparer.Ordinal);
            using (var hash = new CatalogHashCalculator(SchemaVersion))
            {
                int copies = 0;
                foreach (CatalogFileDto file in manifest.Files)
                    if (selected.Contains(file.ExpansionId))
                        copies = checked(copies + LoadDeck(file, definitions, hash, verifyManifestHashes));

                string[] selectedInManifestOrder = manifest.Expansions.Select(expansion => expansion.ExpansionId)
                    .Where(selected.Contains).ToArray();
                return new LoadedCardCatalog(selectedInManifestOrder, definitions, hash.Finish(), copies);
            }
        }

        private static Dictionary<string, CatalogExpansionDto> ValidateManifest(CatalogManifestDto manifest)
        {
            if (manifest.SchemaVersion != SchemaVersion || string.IsNullOrWhiteSpace(manifest.CatalogName))
                throw new InvalidDataException("Invalid card catalog manifest schema or name.");

            var expansions = new Dictionary<string, CatalogExpansionDto>(StringComparer.Ordinal);
            foreach (CatalogExpansionDto expansion in manifest.Expansions)
            {
                if (expansion == null || string.IsNullOrWhiteSpace(expansion.ExpansionId) ||
                    expansion.ExpansionId.Contains("\0") || expansion.TotalCopies < 1 ||
                    !expansions.TryAdd(expansion.ExpansionId, expansion))
                    throw new InvalidDataException("Invalid or duplicate expansion in the card catalog manifest.");
            }

            if (!expansions.TryGetValue(BaseExpansion, out var baseExpansion) || !baseExpansion.IsRequired)
                throw new InvalidDataException("The base_game expansion must be declared as required.");

            ValidateManifestFiles(manifest, expansions);
            return expansions;
        }

        private static void ValidateManifestFiles(CatalogManifestDto manifest, Dictionary<string, CatalogExpansionDto> expansions)
        {
            var filePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var deckKeys = new HashSet<(string, CardDeckType)>();
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (CatalogFileDto file in manifest.Files)
            {
                if (file == null || !expansions.ContainsKey(file.ExpansionId) || file.UniqueDefinitions < 1 ||
                    file.TotalCopies < file.UniqueDefinitions || !IsSha256(file.Sha256))
                    throw new InvalidDataException("Invalid file entry in the card catalog manifest.");

                CatalogFileProvider.ValidateRelativePath(file.File);
                CardDeckType deck = CatalogEnumMaps.Read(CatalogEnumMaps.CardDeckTypeValues, file.DeckType, "deck_type");
                if (!filePaths.Add(file.File.Replace('\\', '/')) || !deckKeys.Add((file.ExpansionId, deck)))
                    throw new InvalidDataException($"Duplicate catalog file or deck: '{file.File}'.");

                totals.TryGetValue(file.ExpansionId, out int total);
                totals[file.ExpansionId] = checked(total + file.TotalCopies);
            }

            foreach (var expansion in expansions.Values)
                if (!totals.TryGetValue(expansion.ExpansionId, out int total) || total != expansion.TotalCopies)
                    throw new InvalidDataException($"Copy count differs from manifest for '{expansion.ExpansionId}'.");

            if (totals.Values.Sum() != manifest.TotalCopies)
                throw new InvalidDataException("The total card count differs from the manifest.");
        }

        private int LoadDeck(CatalogFileDto file, Dictionary<string, CardDefinition> definitions,
            CatalogHashCalculator catalogHash, bool verifyManifestHashes)
        {
            string canonicalJson = ReadFile(file.File);
            byte[] fileHash = CatalogHashCalculator.FileHash(canonicalJson);
            if (verifyManifestHashes && !string.Equals(BitConverter.ToString(fileHash).Replace("-", ""), file.Sha256,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"SHA-256 mismatch in '{file.File}'.");

            var deck = ReadDocument<CardDeckFileDto>(canonicalJson, file.File);
            if (deck.SchemaVersion != SchemaVersion || !string.Equals(deck.ExpansionId, file.ExpansionId, StringComparison.Ordinal) ||
                !string.Equals(deck.DeckType, file.DeckType, StringComparison.Ordinal) ||
                deck.UniqueDefinitions != file.UniqueDefinitions || deck.Cards.Length != file.UniqueDefinitions ||
                deck.TotalCopies != file.TotalCopies)
                throw new InvalidDataException($"Deck header or definition count differs from manifest in '{file.File}'.");

            int copies = 0;
            foreach (CardDefinitionDto card in deck.Cards)
            {
                CardDefinition definition = ConvertCard(card, deck, file.File);
                if (!definitions.TryAdd(definition.CardId, definition))
                    throw new InvalidDataException($"Duplicate card_id '{definition.CardId}' in '{file.File}'.");
                copies = checked(copies + definition.CopyCount);
            }

            if (copies != file.TotalCopies)
                throw new InvalidDataException($"Card copy counts do not match total_copies in '{file.File}'.");
            catalogHash.AppendFile(file.ExpansionId, file.File, fileHash);
            return copies;
        }

        private CardDefinition ConvertCard(CardDefinitionDto card, CardDeckFileDto deck, string filename)
        {
            try
            {
                ValidateCard(card, deck);
                var restrictions = new CardRestrictions(card.Restrictions.AllowedClasses, card.Restrictions.ForbiddenClasses,
                    card.Restrictions.AllowedRaces, card.Restrictions.ForbiddenRaces, CatalogEnumMaps.ReadGender(card.Restrictions.RequiredGender));
                var bonus = new CardBonus(card.Bonus.BaseBonus,
                    CatalogEnumMaps.Read(CatalogEnumMaps.BonusCombineModeValues, card.Bonus.BonusCombineMode, "bonus_combine_mode"),
                    card.Bonus.ConditionalBonuses.Select(condition => condition == null
                        ? throw new InvalidDataException("A conditional bonus is null.")
                        : new CardConditionalBonus(condition.ConditionType, condition.ConditionValue, condition.Delta, condition.Notes)).ToArray());
                WarnIfRestrictionsContainDuplicates(card, restrictions);
                return new CardDefinition(
                    card.CardId, card.ExpansionId,
                    CatalogEnumMaps.Read(CatalogEnumMaps.CardDeckTypeValues, card.DeckType, "deck_type"),
                    CatalogEnumMaps.Read(CatalogEnumMaps.CardCategoryValues, card.Category, "category"),
                    card.CopyCount, card.ArtAssetId, card.ArtAssetVariants,
                    CatalogEnumMaps.Read(CatalogEnumMaps.CardTimingWindowValues, card.TimingWindow, "timing_window"),
                    card.SpecialHandlerId, bonus, restrictions, ConvertEnhancer(card.EnhancerData),
                    card.Effects.Select(ConvertEffect).ToArray(), card.GoldValue, card.TitleTr, card.EnglishTitle, card.DescriptionTr,
                    card.SourceCsvIds, CatalogEnumMaps.Read(CatalogEnumMaps.CardSlotValues, card.Slot, "slot"),
                    CatalogEnumMaps.Read(CatalogEnumMaps.CardOverlaySlotValues, card.OverlaySlot, "overlay_slot"),
                    card.HandSlotDelta, card.IsBig, card.CountsTowardBigLimit, card.UsableFromBackpack, ConvertMonster(card.MonsterData),
                    new CardTags(card.Tags.IsUndead, card.Tags.IsPotion, card.Tags.IsFire, card.Tags.IsClothingOrArmor, card.Tags.NoCorpseLooting));
            }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException($"Invalid card '{card?.CardId}' in '{filename}': {error.Message}", error);
            }
        }

        private static void ValidateCard(CardDefinitionDto card, CardDeckFileDto deck)
        {
            if (card == null || string.IsNullOrWhiteSpace(card.CardId) || string.IsNullOrWhiteSpace(card.TitleTr) ||
                card.CopyCount < 1 || card.ArtAssetVariants.Length != card.CopyCount ||
                !IsArtKey(card.ArtAssetId) || !card.ArtAssetVariants.All(IsArtKey))
                throw new InvalidDataException("Invalid card identity, copy count, title or illustration key.");

            if (!string.Equals(card.ExpansionId, deck.ExpansionId, StringComparison.Ordinal) ||
                !string.Equals(card.DeckType, deck.DeckType, StringComparison.Ordinal))
                throw new InvalidDataException("Card expansion or deck differs from its file header.");
        }

        private void WarnIfRestrictionsContainDuplicates(CardDefinitionDto card, CardRestrictions restrictions)
        {
            if (restrictions.AllowedClasses.Count != card.Restrictions.AllowedClasses.Length ||
                restrictions.ForbiddenClasses.Count != card.Restrictions.ForbiddenClasses.Length ||
                restrictions.AllowedRaces.Count != card.Restrictions.AllowedRaces.Length ||
                restrictions.ForbiddenRaces.Count != card.Restrictions.ForbiddenRaces.Length)
                _warn($"catalog_duplicate_restriction card_id={card.CardId}");
        }

        private static bool IsArtKey(string key) =>
            !string.IsNullOrWhiteSpace(key) && key.IndexOfAny(ArtPathCharacters) < 0 && !Path.HasExtension(key);

        private static bool IsSha256(string text) =>
            text != null && text.Length == 64 && text.All(Uri.IsHexDigit);

        private static CardEnhancerData ConvertEnhancer(EnhancerDataDto enhancer) =>
            enhancer == null ? null : new CardEnhancerData(enhancer.MonsterLevelDelta, enhancer.TreasureDelta,
                enhancer.ItemBonusDelta, enhancer.AddsUndeadTag, enhancer.RequiresNonUndead, enhancer.MutuallyExclusiveWith);

        private static CardMonsterData ConvertMonster(MonsterDataDto monster)
        {
            if (monster == null)
                return null;

            MonsterTransformationDto transform = monster.TransformToItem;
            var item = transform == null ? null : new CardMonsterTransformation(transform.TitleTr,
                CatalogEnumMaps.Read(CatalogEnumMaps.CardSlotValues, transform.Slot, "transform_to_item.slot"),
                transform.BaseBonus, transform.GoldValue, transform.IsBig);
            return new CardMonsterData(monster.MonsterLevel, monster.TreasuresReward, monster.LevelsReward, monster.EscapeModifier,
                monster.CannotRunAway, monster.WillNotPursueLevelLte, monster.BadStuffTr, monster.NoCorpseLooting, item);
        }

        private static CardEffect ConvertEffect(EffectDto effect)
        {
            if (effect == null)
                throw new InvalidDataException("An effect is null.");
            return new CardEffect(effect.Trigger, effect.Target, effect.Action, ConvertValue(effect.Value), effect.Notes);
        }

        private static EffectValue ConvertValue(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null)
                return default;
            switch (value.Type)
            {
                case JTokenType.Integer: return EffectValue.FromInt(value.Value<long>());
                case JTokenType.Float: return EffectValue.FromDouble(value.Value<double>());
                case JTokenType.Boolean: return EffectValue.FromBool(value.Value<bool>());
                case JTokenType.String: return EffectValue.FromString(value.Value<string>());
                case JTokenType.Array when value.All(item => item.Type == JTokenType.String):
                    return EffectValue.FromStringList(value.Values<string>().ToArray());
                default: return EffectValue.FromRawJson(value.ToString(Formatting.None));
            }
        }

        private string ReadFile(string filename)
        {
            CatalogFileProvider.ValidateRelativePath(filename);
            try
            {
                return CatalogHashCalculator.ReadNormalized(_files.ReadAllBytes(filename));
            }
            catch (System.Text.DecoderFallbackException error)
            {
                throw new InvalidDataException($"Invalid UTF-8 in '{filename}'.", error);
            }
        }

        private static T ReadDocument<T>(string json, string filename) where T : class
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(json, SerializerSettings) ??
                    throw new InvalidDataException($"Empty catalog document '{filename}'.");
            }
            catch (JsonException error)
            {
                throw new InvalidDataException($"Invalid catalog JSON in '{filename}': {error.Message}", error);
            }
        }
    }

    /// <summary>Resolves an extensionless catalog illustration key for a physical copy.</summary>
    public sealed class CatalogCardArtProvider : ICardArtProvider
    {
        /// <inheritdoc />
        public string GetArtAssetId(CardDefinition card, int copyIndex)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));
            if ((uint)copyIndex >= (uint)card.CopyCount)
                throw new ArgumentOutOfRangeException(nameof(copyIndex));

            return card.ArtAssetVariants[copyIndex];
        }
    }
}
