using System.Collections.Generic;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>Loads and validates the card definitions for a package selection.</summary>
    public interface ICardCatalogLoader
    {
        /// <summary>Loads the requested and mandatory expansions or throws on invalid data.</summary>
        LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> enabledExpansionIds, bool verifyManifestHashes);
    }
}
