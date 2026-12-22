namespace Munchkin.Foundation.Contracts
{
    /// <summary>Reads files relative to the Data/Cards boundary.</summary>
    public interface ICatalogFileProvider
    {
        /// <summary>Reads one relative catalog file, rejecting rooted and escaping paths.</summary>
        byte[] ReadAllBytes(string relativePath);
    }
}
