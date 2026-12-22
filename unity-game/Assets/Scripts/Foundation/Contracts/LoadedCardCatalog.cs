using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>An immutable package selection and its validated definitions.</summary>
    public sealed class LoadedCardCatalog
    {
        private readonly byte[] _catalogSha256;

        /// <summary>Snapshots the selection, card definitions, and catalog digest.</summary>
        public LoadedCardCatalog(
            IReadOnlyCollection<string> enabledExpansionIds,
            IReadOnlyDictionary<string, CardDefinition> cardsById,
            byte[] catalogSha256,
            int totalPhysicalCopies)
        {
            if (catalogSha256 == null || catalogSha256.Length != 32)
                throw new ArgumentException("A SHA-256 digest must contain 32 bytes.", nameof(catalogSha256));

            EnabledExpansionIds = Array.AsReadOnly(enabledExpansionIds.ToArray());
            var definitions = new Dictionary<string, CardDefinition>(StringComparer.Ordinal);
            foreach (var entry in cardsById)
                definitions.Add(entry.Key, entry.Value);
            CardsById = new ReadOnlyDictionary<string, CardDefinition>(definitions);
            _catalogSha256 = (byte[])catalogSha256.Clone();
            TotalPhysicalCopies = totalPhysicalCopies;
        }

        public IReadOnlyCollection<string> EnabledExpansionIds { get; }
        public IReadOnlyDictionary<string, CardDefinition> CardsById { get; }
        public byte[] CatalogSha256 => (byte[])_catalogSha256.Clone();
        public int TotalPhysicalCopies { get; }
    }
}
