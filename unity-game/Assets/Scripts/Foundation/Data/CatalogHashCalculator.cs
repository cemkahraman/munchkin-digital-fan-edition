using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Munchkin.Foundation.Data
{
    internal sealed class CatalogHashCalculator : IDisposable
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private static readonly byte[] Separator = { 0 };
        private readonly IncrementalHash _combined = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        public CatalogHashCalculator(int schemaVersion)
        {
            var version = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(version, schemaVersion);
            _combined.AppendData(version);
        }

        public static string ReadNormalized(byte[] bytes)
        {
            int offset = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
            return StrictUtf8.GetString(bytes, offset, bytes.Length - offset).Replace("\r\n", "\n");
        }

        public static byte[] FileHash(string canonicalJson)
        {
            using (var hash = SHA256.Create())
                return hash.ComputeHash(StrictUtf8.GetBytes(canonicalJson));
        }

        public void AppendFile(string expansionId, string filename, byte[] fileHash)
        {
            _combined.AppendData(StrictUtf8.GetBytes(expansionId));
            _combined.AppendData(Separator);
            _combined.AppendData(StrictUtf8.GetBytes(filename));
            _combined.AppendData(Separator);
            _combined.AppendData(fileHash);
        }

        public byte[] Finish() => _combined.GetHashAndReset();

        public void Dispose() => _combined.Dispose();
    }
}
