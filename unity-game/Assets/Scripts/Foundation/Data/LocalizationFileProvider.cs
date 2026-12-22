using System.IO;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Data
{
    public sealed class LocalizationFileProvider : ILocalizationFileProvider
    {
        private readonly string _root;

        public LocalizationFileProvider(string streamingAssetsPath) =>
            _root = Path.GetFullPath(Path.Combine(streamingAssetsPath, "Data", "Localization"));

        public byte[] ReadAllBytes(string relativePath)
        {
            string[] segments = CatalogFileProvider.ValidateRelativePath(relativePath);
            RejectLink(Path.GetDirectoryName(_root));
            RejectLink(_root);
            string path = _root;
            foreach (string segment in segments)
            {
                path = Path.Combine(path, segment);
                RejectLink(path);
            }
            return File.ReadAllBytes(path);
        }

        private static void RejectLink(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Localization links are not supported.");
        }
    }
}
