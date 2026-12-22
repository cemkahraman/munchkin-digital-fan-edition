using System;
using System.IO;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Data
{
    /// <summary>Reads a PC catalog under StreamingAssets/Data/Cards.</summary>
    public sealed class CatalogFileProvider : ICatalogFileProvider
    {
        private static readonly char[] InvalidSegmentCharacters = Path.GetInvalidFileNameChars();
        private readonly string _cardsRoot;

        /// <summary>Resolves the catalog root from the application's StreamingAssets path.</summary>
        public CatalogFileProvider(string streamingAssetsPath)
        {
            if (string.IsNullOrWhiteSpace(streamingAssetsPath))
                throw new ArgumentException("A StreamingAssets path is required.", nameof(streamingAssetsPath));
            _cardsRoot = Path.GetFullPath(Path.Combine(streamingAssetsPath, "Data", "Cards"));
        }

        /// <inheritdoc />
        public byte[] ReadAllBytes(string relativePath)
        {
            string[] parts = ValidateRelativePath(relativePath);
            RejectLink(Path.GetDirectoryName(_cardsRoot));
            RejectLink(_cardsRoot);
            string path = _cardsRoot;
            foreach (string part in parts)
            {
                path = Path.Combine(path, part);
                RejectLink(path);
            }

            return File.ReadAllBytes(path);
        }

        internal static string[] ValidateRelativePath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) ||
                relativePath[0] == '\\' || relativePath.Contains(":") || relativePath.Contains("\0"))
                throw new InvalidDataException($"Invalid relative catalog path: '{relativePath}'.");
            string[] parts = relativePath.Split('/', '\\');
            foreach (string part in parts)
            {
                if (part.Length == 0 || part.IndexOfAny(InvalidSegmentCharacters) >= 0 || part.EndsWith(".", StringComparison.Ordinal) ||
                    part.EndsWith(" ", StringComparison.Ordinal))
                    throw new InvalidDataException($"Invalid relative catalog path: '{relativePath}'.");
            }
            return parts;
        }

        private static void RejectLink(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"Catalog path contains a link: '{path}'.");
        }
    }
}
