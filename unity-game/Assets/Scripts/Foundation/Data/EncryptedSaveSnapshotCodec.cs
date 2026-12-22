using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Munchkin.Foundation.Contracts;
using Newtonsoft.Json;

namespace Munchkin.Foundation.Data
{
    /// <summary>Versioned MPCS envelope with authenticated metadata and bounded decompression.</summary>
    public sealed class EncryptedSaveSnapshotCodec : ISaveSnapshotCodec, IDisposable
    {
        public const int HeaderBytes = 70;
        public const int MaxEnvelopeBytes = 65536;
        public const int MaxDecompressedBytes = 524288;
        private readonly byte[] _material;
        private bool _disposed;

        public EncryptedSaveSnapshotCodec(byte[] keyMaterial)
        {
            if (keyMaterial == null || keyMaterial.Length < 32)
                throw new ArgumentException("At least 256 bits of key material are required.", nameof(keyMaterial));
            _material = (byte[])keyMaterial.Clone();
        }

        public byte[] Seal(in MatchSnapshot snapshot, long savedUtcUnixSeconds)
        {
            ThrowIfDisposed();
            if (snapshot == null || savedUtcUnixSeconds < 0)
                throw new ArgumentException("Invalid save metadata.");
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
                rng.GetBytes(iv);
            }
            byte[] enc = HkdfSha256.Derive(_material, salt, "MPCS-v1-enc", snapshot.MatchId);
            byte[] mac = HkdfSha256.Derive(_material, salt, "MPCS-v1-mac", snapshot.MatchId);
            byte[] plain = null;
            byte[] compressed = null;
            try
            {
                using (var json = new MemoryStream())
                {
                    using (var writer = new StreamWriter(json, new UTF8Encoding(false), 4096, true))
                    using (var text = new JsonTextWriter(writer))
                        Serializer().Serialize(text, snapshot);
                    if (json.Length > MaxDecompressedBytes)
                        throw new InvalidDataException("Snapshot exceeds the decompression limit.");
                    plain = json.ToArray();
                    Array.Clear(json.GetBuffer(), 0, (int)json.Length);
                }
                using (var buffer = new MemoryStream())
                {
                    using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, true))
                        gzip.Write(plain, 0, plain.Length);
                    compressed = buffer.ToArray();
                    Array.Clear(buffer.GetBuffer(), 0, (int)buffer.Length);
                }
                using var aes = CreateAes(enc, iv);
                using var encryptor = aes.CreateEncryptor();
                byte[] cipher = encryptor.TransformFinalBlock(compressed, 0, compressed.Length);
                var result = new byte[HeaderBytes + cipher.Length + 32];
                if (result.Length > MaxEnvelopeBytes)
                    throw new InvalidDataException("Encrypted snapshot exceeds the disk limit.");
                Encoding.ASCII.GetBytes("MPCS").CopyTo(result, 0);
                BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(4), 1);
                snapshot.MatchId.ToByteArray().CopyTo(result, 6);
                BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(22), snapshot.CompletedTurn);
                BinaryPrimitives.WriteInt64LittleEndian(result.AsSpan(26), savedUtcUnixSeconds);
                salt.CopyTo(result, 34);
                iv.CopyTo(result, 50);
                BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(66), cipher.Length);
                cipher.CopyTo(result, HeaderBytes);
                using var hmac = new HMACSHA256(mac);
                hmac.ComputeHash(result, 0, result.Length - 32).CopyTo(result, result.Length - 32);
                return result;
            }
            finally
            {
                Clear(enc);
                Clear(mac);
                Clear(plain);
                Clear(compressed);
            }
        }

        public bool TryVerifyHeader(ReadOnlySpan<byte> envelope, out SaveHeaderMetadata header)
        {
            ThrowIfDisposed();
            header = default;
            if (!TryReadHeader(envelope, out SaveHeaderMetadata candidate))
                return false;
            byte[] mac = HkdfSha256.Derive(_material, envelope.Slice(34, 16).ToArray(),
                "MPCS-v1-mac", candidate.MatchId);
            byte[] authenticated = envelope.Slice(0, envelope.Length - 32).ToArray();
            try
            {
                using var hmac = new HMACSHA256(mac);
                byte[] expected = hmac.ComputeHash(authenticated);
                if (!EqualMac(expected, envelope.Slice(envelope.Length - 32)))
                    return false;
                header = candidate;
                return true;
            }
            finally
            {
                Clear(mac);
            }
        }

        public MatchSnapshot Unseal(ReadOnlySpan<byte> envelope)
        {
            if (!TryVerifyHeader(envelope, out SaveHeaderMetadata header))
                throw new InvalidDataException("Save authentication failed.");
            byte[] enc = HkdfSha256.Derive(_material, envelope.Slice(34, 16).ToArray(),
                "MPCS-v1-enc", header.MatchId);
            byte[] compressed = null;
            try
            {
                using var aes = CreateAes(enc, envelope.Slice(50, 16).ToArray());
                using var decryptor = aes.CreateDecryptor();
                byte[] cipher = envelope.Slice(HeaderBytes, envelope.Length - HeaderBytes - 32).ToArray();
                compressed = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
                using var input = new MemoryStream(compressed, false);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                using var plain = new MemoryStream();
                byte[] block = new byte[4096];
                try
                {
                    int read;
                    while ((read = gzip.Read(block, 0, block.Length)) != 0)
                    {
                        if (plain.Length + read > MaxDecompressedBytes)
                            throw new InvalidDataException("Save exceeds the decompression limit.");
                        plain.Write(block, 0, read);
                    }
                    plain.Position = 0;
                    using var reader = new StreamReader(plain, new UTF8Encoding(false, true), false, 4096, true);
                    using var json = new JsonTextReader(reader) { MaxDepth = 32, DateParseHandling = DateParseHandling.None };
                    MatchSnapshot snapshot = Serializer().Deserialize<MatchSnapshot>(json);
                    if (snapshot == null || snapshot.MatchId != header.MatchId || snapshot.CompletedTurn != header.TurnNumber ||
                        json.Read())
                        throw new InvalidDataException("Save header and snapshot do not agree.");
                    return snapshot;
                }
                finally
                {
                    Clear(block);
                    Array.Clear(plain.GetBuffer(), 0, (int)plain.Length);
                }
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("Invalid snapshot JSON.", exception);
            }
            finally
            {
                Clear(enc);
                Clear(compressed);
            }
        }

        public static bool TryReadHeader(ReadOnlySpan<byte> envelope, out SaveHeaderMetadata header)
        {
            header = default;
            if (envelope.Length < HeaderBytes + 48 || envelope.Length > MaxEnvelopeBytes ||
                envelope[0] != 'M' || envelope[1] != 'P' || envelope[2] != 'C' || envelope[3] != 'S' ||
                BinaryPrimitives.ReadUInt16LittleEndian(envelope.Slice(4)) != 1)
                return false;
            int length = BinaryPrimitives.ReadInt32LittleEndian(envelope.Slice(66));
            int turn = BinaryPrimitives.ReadInt32LittleEndian(envelope.Slice(22));
            long saved = BinaryPrimitives.ReadInt64LittleEndian(envelope.Slice(26));
            var match = new Guid(envelope.Slice(6, 16));
            if (length <= 0 || length % 16 != 0 || length != envelope.Length - HeaderBytes - 32 ||
                match == Guid.Empty || turn < 1 || turn == int.MaxValue || saved < 0)
                return false;
            header = new SaveHeaderMetadata(1, match, turn, saved);
            return true;
        }

        public void Dispose()
        {
            Clear(_material);
            _disposed = true;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(EncryptedSaveSnapshotCodec));
        }

        private static JsonSerializer Serializer() => JsonSerializer.Create(new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.None, MissingMemberHandling = MissingMemberHandling.Error,
            Culture = CultureInfo.InvariantCulture, MaxDepth = 32, DateParseHandling = DateParseHandling.None
        });

        private static Aes CreateAes(byte[] key, byte[] iv)
        {
            var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = key;
            aes.IV = iv;
            return aes;
        }

        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        private static bool EqualMac(byte[] expected, ReadOnlySpan<byte> actual)
        {
            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
                difference |= expected[i] ^ actual[i];
            return difference == 0;
        }

        private static void Clear(byte[] bytes)
        {
            if (bytes != null)
                Array.Clear(bytes, 0, bytes.Length);
        }
    }
}
