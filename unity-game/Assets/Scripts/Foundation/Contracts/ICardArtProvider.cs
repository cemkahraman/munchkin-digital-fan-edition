namespace Munchkin.Foundation.Contracts
{
    /// <summary>Resolves the catalog's extensionless illustration keys.</summary>
    public interface ICardArtProvider
    {
        /// <summary>Resolves the illustration key for a specific physical card copy.</summary>
        string GetArtAssetId(CardDefinition card, int copyIndex);
    }
}
