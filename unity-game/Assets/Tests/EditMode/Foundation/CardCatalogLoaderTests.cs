using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Foundation
{
    public sealed class CardCatalogLoaderTests
    {
        private const string Manifest = "catalog_manifest.json";
        private const string BaseDoor = "cards_base_door.json";
        private const string BaseTreasure = "cards_base_treasure.json";
        private const string BaseHash = "a2d8019ea5f158574f6825c6fec4d69016c2f05ec24f7d1b5e88d7cfca6bd261";
        private const string AllHash = "f237ba9aaf1976fc4d32ca3adfabb229601785158b91a909600e535e95691aee";

        [TestCase(false, 147, 73, 95, BaseHash)]
        [TestCase(true, 249, 117, 159, AllHash)]
        public void CommittedCatalog_ValidatesPackageCountsAndFramedHash(bool expanded,
            int expectedDefinitions, int expectedTreasures, int expectedDoors, string expectedHash)
        {
            var warnings = new List<string>();
            var loader = new CardCatalogLoader(DiskProvider(), warnings.Add);
            string[] selection = expanded ? new[] { "unnatural_axe", "base_game" } : Array.Empty<string>();
            LoadedCardCatalog catalog = loader.LoadAndValidate(selection, true);

            Assert.That(catalog.CardsById.Count, Is.EqualTo(expectedDefinitions));
            Assert.That(catalog.TotalPhysicalCopies, Is.EqualTo(expectedTreasures + expectedDoors));
            Assert.That(catalog.CardsById.Values.Where(card => card.DeckType == CardDeckType.Treasure).Sum(card => card.CopyCount),
                Is.EqualTo(expectedTreasures));
            Assert.That(catalog.CardsById.Values.Where(card => card.DeckType == CardDeckType.Door).Sum(card => card.CopyCount),
                Is.EqualTo(expectedDoors));
            Assert.That(catalog.CardsById.Values.All(card => !string.IsNullOrEmpty(card.ExpansionId) &&
                !string.IsNullOrEmpty(card.ArtAssetId) && card.ArtAssetVariants.Count == card.CopyCount), Is.True);
            Assert.That(ToHex(catalog.CatalogSha256), Is.EqualTo(expectedHash));
            Assert.That(catalog.CardsById["base_kneepads_of_allure"].Restrictions.ForbiddenClasses.Count, Is.EqualTo(1));
            Assert.That(warnings.Count(message => message.Contains("base_kneepads_of_allure")), Is.EqualTo(1));
        }

        [Test]
        public void CombinedHash_StableAcrossSelectionOrderAndPortableFileEncoding()
        {
            var files = new ModifiedFiles();
            files.Change(BaseDoor, json => "\uFEFF" + json.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            var loader = new CardCatalogLoader(files);
            var first = loader.LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            var second = loader.LoadAndValidate(new[] { "unnatural_axe", "base_game", "base_game" }, true);
            Assert.That(first.CatalogSha256, Is.EqualTo(second.CatalogSha256));
            Assert.That(ToHex(first.CatalogSha256), Is.EqualTo(AllHash));
            byte[] digest = first.CatalogSha256;
            digest[0] ^= 0xff;
            Assert.That(first.CatalogSha256, Is.EqualTo(second.CatalogSha256));
        }

        [TestCase("malformed")]
        [TestCase("unknown")]
        [TestCase("missing")]
        [TestCase("missing_nullable")]
        [TestCase("duplicate")]
        [TestCase("wrong_case")]
        [TestCase("copies")]
        [TestCase("variants")]
        public void InvalidDeck_ThrowsBeforePublishingCatalog(string fault)
        {
            var files = new ModifiedFiles();
            files.Change(BaseDoor, json => fault switch
            {
                "malformed" => "{",
                "unknown" => ReplaceFirst(json, "\"schema_version\":", "\"schema_verzon\":"),
                "missing" => ReplaceFirst(json, "\"title_tr\": \"3872 Ork\",", ""),
                "missing_nullable" => ReplaceFirst(json, "\"gold_value\": null,", ""),
                "duplicate" => ReplaceFirst(json, "\"base_3_872_orcs\"", "\"" + SecondCardId(json) + "\""),
                "wrong_case" => ReplaceFirst(json, "\"immediate_on_draw\"", "\"IMMEDIATE_ON_DRAW\""),
                "copies" => ReplaceFirst(json, "\"total_copies\": 95", "\"total_copies\": 96"),
                "variants" => ReplaceFirst(json, "\"copy_count\": 1", "\"copy_count\": 2"),
                _ => throw new ArgumentOutOfRangeException(nameof(fault)),
            });
            var error = Assert.Throws<InvalidDataException>(() =>
                new CardCatalogLoader(files).LoadAndValidate(Array.Empty<string>(), false));
            Assert.That(error.Message, Does.Contain(BaseDoor));
        }

        [Test]
        public void ChangedFile_WithHashVerification_IsRejected()
        {
            var files = new ModifiedFiles();
            files.Change(BaseTreasure, json => json + "\n");
            var error = Assert.Throws<InvalidDataException>(() =>
                new CardCatalogLoader(files).LoadAndValidate(Array.Empty<string>(), true));
            Assert.That(error.Message, Does.Contain("SHA-256").And.Contain(BaseTreasure));
        }

        [TestCase("../outside.json")]
        [TestCase(@"nested\..\outside.json")]
        [TestCase(@"C:\outside.json")]
        [TestCase("/outside.json")]
        [TestCase(@"\\server\share\outside.json")]
        public void Traversal_IsRejectedByProviderAndManifest(string relativePath)
        {
            Assert.Throws<InvalidDataException>(() => DiskProvider().ReadAllBytes(relativePath));
            var files = new ModifiedFiles();
            files.Change(Manifest, json => json.Replace(BaseDoor, relativePath.Replace("\\", "\\\\")));
            Assert.Throws<InvalidDataException>(() =>
                new CardCatalogLoader(files).LoadAndValidate(Array.Empty<string>(), false));
            Assert.That(files.Requests, Is.EqualTo(new[] { Manifest }));
        }

        [Test]
        public void IllustrationKeys_ResolveByCopyIndex()
        {
            var catalog = new CardCatalogLoader(DiskProvider()).LoadAndValidate(new[] { "unnatural_axe" }, true);
            CardDefinition card = catalog.CardsById.Values.First(value => value.CopyCount > 1);
            ICardArtProvider art = new CatalogCardArtProvider();
            for (int index = 0; index < card.CopyCount; index++)
            {
                Assert.That(art.GetArtAssetId(card, index), Is.EqualTo(card.ArtAssetVariants[index]));
                Assert.That(Path.HasExtension(art.GetArtAssetId(card, index)), Is.False);
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => art.GetArtAssetId(card, card.CopyCount));
        }

        private static CatalogFileProvider DiskProvider() => new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath);

        private static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        private static string ReplaceFirst(string json, string oldValue, string newValue)
        {
            int index = json.IndexOf(oldValue, StringComparison.Ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), oldValue);
            return json.Substring(0, index) + newValue + json.Substring(index + oldValue.Length);
        }

        private static string SecondCardId(string json)
        {
            var matches = System.Text.RegularExpressions.Regex.Matches(json, "\"card_id\"\\s*:\\s*\"([^\"]+)\"");
            return matches[1].Groups[1].Value;
        }

        private sealed class ModifiedFiles : ICatalogFileProvider
        {
            private readonly CatalogFileProvider _baseProvider = DiskProvider();
            private readonly Dictionary<string, Func<string, string>> _changes = new Dictionary<string, Func<string, string>>();
            public List<string> Requests { get; } = new List<string>();

            public void Change(string filename, Func<string, string> transform) => _changes.Add(filename, transform);

            public byte[] ReadAllBytes(string relativePath)
            {
                Requests.Add(relativePath);
                byte[] source = _baseProvider.ReadAllBytes(relativePath);
                return _changes.TryGetValue(relativePath, out var transform)
                    ? Encoding.UTF8.GetBytes(transform(Encoding.UTF8.GetString(source).TrimStart('\uFEFF')))
                    : source;
            }
        }
    }
}
