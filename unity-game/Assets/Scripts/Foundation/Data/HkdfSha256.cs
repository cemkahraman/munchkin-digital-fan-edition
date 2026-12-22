using System;
using System.Security.Cryptography;
using System.Text;

namespace Munchkin.Foundation.Data
{
    /// <summary>RFC 5869 extract and one-block expand for a 256-bit purpose-specific key.</summary>
    public static class HkdfSha256
    {
        public static byte[] Derive(byte[] material, byte[] salt, string purpose, Guid matchId)
        {
            using var extract = new HMACSHA256(salt);
            byte[] prk = extract.ComputeHash(material);
            byte[] info = Encoding.ASCII.GetBytes(purpose);
            var input = new byte[info.Length + 17];
            Buffer.BlockCopy(info, 0, input, 0, info.Length);
            Buffer.BlockCopy(matchId.ToByteArray(), 0, input, info.Length, 16);
            input[input.Length - 1] = 1;
            try
            {
                using var expand = new HMACSHA256(prk);
                return expand.ComputeHash(input);
            }
            finally
            {
                Array.Clear(prk, 0, prk.Length);
                Array.Clear(input, 0, input.Length);
            }
        }
    }
}
