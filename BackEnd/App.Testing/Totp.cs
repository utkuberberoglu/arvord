using System.Security.Cryptography;

namespace App.Testing
{
    /// <summary>
    /// The code an authenticator app shows (RFC 6238: HMAC-SHA1, 30 seconds, 6 digits), written here from the RFC and not
    /// taken from the product - so a test that signs in with it checks the product against the standard.
    /// </summary>
    public static class Totp
    {
        public static string Code(string base32Key, DateTime utc)
        {
            var secret = FromBase32(base32Key);
            var counter = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds() / 30;
            var message = BitConverter.GetBytes(counter);
            if (BitConverter.IsLittleEndian)
                Array.Reverse(message);
            var hash = HMACSHA1.HashData(secret, message);
            var offset = hash[^1] & 0x0F;
            var binary = (hash[offset] & 0x7F) << 24 | hash[offset + 1] << 16 | hash[offset + 2] << 8 | hash[offset + 3];
            return (binary % 1_000_000).ToString("D6");
        }

        /// <summary>RFC 4648 base32 (spaces and case ignored, as people type it from a screen).</summary>
        public static byte[] FromBase32(string text)
        {
            const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
            var clean = new string(text.Where(c => !char.IsWhiteSpace(c) && c != '=').Select(char.ToUpperInvariant).ToArray());
            var bytes = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (var c in clean)
            {
                var value = letters.IndexOf(c);
                if (value < 0)
                    throw new FormatException($"'{c}' is not base32.");
                buffer = buffer << 5 | value;
                bits += 5;
                if (bits >= 8)
                {
                    bytes.Add((byte)(buffer >> (bits - 8)));
                    bits -= 8;
                }
            }
            return [.. bytes];
        }
    }
}
