using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;

namespace App.Application.Features.Auth
{
    /// <summary>
    /// Two-step sign-in (user decision 2026-10-27: optional for everyone; our own code). An authenticator app (Microsoft
    /// Authenticator, Google Authenticator...) shows a six-digit code that changes every 30 seconds (TOTP, RFC 6238); the
    /// key it is made from is kept encrypted with the password key (Users.AuthenticatorKey). Ten one-time recovery codes
    /// for a lost phone, kept as hashes (Users.RecoveryCodes). The one place for all of it.
    /// </summary>
    public interface ITwoFactor
    {
        /// <summary>A new key for setting up, as people type it (letters and digits, in groups of four).</summary>
        string NewKey();

        /// <summary>The link an authenticator app reads from the QR code.</summary>
        string AppLink(string key, string email);

        /// <summary>The code is the key's for now (or 30 seconds either side, for a clock a little off).</summary>
        bool Checks(string key, string code, DateTime now);

        /// <summary>The key as stored (encrypted); and back (null: not readable with this installation's keys).</summary>
        string Seal(string key);
        string? Open(string? sealedKey);

        /// <summary>Ten new recovery codes: what the person writes down, and what is stored.</summary>
        (List<string> Codes, string Stored) NewRecoveryCodes();

        /// <summary>Uses a recovery code: what is stored afterwards (null: it was the last one), or false when it is not one.</summary>
        bool TryUseRecoveryCode(string? stored, string code, out string? left);

        int RecoveryCodesLeft(string? stored);
    }

    public sealed class TwoFactor(IAuthKeys keys, IOptions<AuthOption> options) : ITwoFactor
    {
        private const string Format = "v1";
        private const int KeyBytes = 20;           // 160 bits, as RFC 4226 recommends
        private const int Step = 30;
        private const int Digits = 6;
        private const int RecoveryCount = 10;
        // Base32 without the letters people misread (no 0/O, 1/I/L), for the recovery codes only.
        private const string CodeLetters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        private const string Base32Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public string NewKey()
        {
            var text = ToBase32(RandomNumberGenerator.GetBytes(KeyBytes));
            return string.Join(' ', Enumerable.Range(0, text.Length / 4).Select(i => text.Substring(i * 4, 4)));
        }

        public string AppLink(string key, string email)
        {
            // The name the authenticator shows above the code: the company's (Auth:IssuerName), "Arvord" without it.
            var issuer = string.IsNullOrWhiteSpace(options.Value.IssuerName) ? "Arvord" : options.Value.IssuerName.Trim();
            return $"otpauth://totp/{Uri.EscapeDataString(issuer + ":" + email)}?secret={Plain(key)}&issuer={Uri.EscapeDataString(issuer)}"
                + $"&algorithm=SHA1&digits={Digits}&period={Step}";
        }

        public bool Checks(string key, string code, DateTime now)
        {
            var digits = new string(code.Where(char.IsDigit).ToArray());
            if (digits.Length != Digits || FromBase32(Plain(key)) is not { } secret)
                return false;
            var counter = new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc)).ToUnixTimeSeconds() / Step;
            var found = false;
            for (var drift = -1; drift <= 1; drift++)
                found |= CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(CodeAt(secret, counter + drift)), Encoding.ASCII.GetBytes(digits));
            return found;
        }

        public string Seal(string key)
        {
            var current = keys.Current ?? throw new InvalidOperationException(keys.Problem);
            var plain = Encoding.ASCII.GetBytes(Plain(key));
            var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
            var cipher = new byte[plain.Length];
            var tag = new byte[AesGcm.TagByteSizes.MaxSize];
            using (var aes = new AesGcm(SubKey(current), tag.Length))
                aes.Encrypt(nonce, plain, cipher, tag);
            return string.Join('$', Format, current.Id, Convert.ToBase64String([.. nonce, .. cipher, .. tag]));
        }

        public string? Open(string? sealedKey)
        {
            if (sealedKey?.Split('$') is not [Format, var keyId, var body] || keys.Find(keyId) is not { } key)
                return null;
            try
            {
                var bytes = Convert.FromBase64String(body);
                var nonceSize = AesGcm.NonceByteSizes.MaxSize;
                var tagSize = AesGcm.TagByteSizes.MaxSize;
                if (bytes.Length <= nonceSize + tagSize)
                    return null;
                var plain = new byte[bytes.Length - nonceSize - tagSize];
                using var aes = new AesGcm(SubKey(key), tagSize);
                aes.Decrypt(bytes.AsSpan(0, nonceSize), bytes.AsSpan(nonceSize, plain.Length), bytes.AsSpan(bytes.Length - tagSize), plain);
                return Encoding.ASCII.GetString(plain);
            }
            catch (Exception exception) when (exception is FormatException or CryptographicException)
            {
                return null;
            }
        }

        public (List<string> Codes, string Stored) NewRecoveryCodes()
        {
            var codes = Enumerable.Range(0, RecoveryCount).Select(_ => NewRecoveryCode()).ToList();
            return (codes, string.Join(';', codes.Select(HashOfCode)));
        }

        public bool TryUseRecoveryCode(string? stored, string code, out string? left)
        {
            left = stored;
            if (string.IsNullOrEmpty(stored))
                return false;
            var hashes = stored.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
            var hash = HashOfCode(code);
            var match = hashes.FirstOrDefault(h => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(h), Encoding.ASCII.GetBytes(hash)));
            if (match is null)
                return false;
            hashes.Remove(match);
            left = hashes.Count == 0 ? null : string.Join(';', hashes);
            return true;
        }

        public int RecoveryCodesLeft(string? stored) =>
            string.IsNullOrEmpty(stored) ? 0 : stored.Split(';', StringSplitOptions.RemoveEmptyEntries).Length;

        // RFC 4226: HMAC-SHA1 of the counter, dynamic truncation, the last six digits.
        private static string CodeAt(byte[] secret, long counter)
        {
            Span<byte> message = stackalloc byte[8];
            for (var i = 7; i >= 0; i--, counter >>= 8)
                message[i] = (byte)(counter & 0xFF);
            var mac = HMACSHA1.HashData(secret, message);
            var offset = mac[^1] & 0x0F;
            var number = ((mac[offset] & 0x7F) << 24) | (mac[offset + 1] << 16) | (mac[offset + 2] << 8) | mac[offset + 3];
            return (number % 1_000_000).ToString("D6");
        }

        // The key AES-GCM uses: made from the password key for this one purpose.
        private static byte[] SubKey(AuthKey key) => HMACSHA256.HashData(key.Bytes, "BPM authenticator key"u8);

        private static string NewRecoveryCode()
        {
            var letters = Enumerable.Range(0, 10).Select(_ => CodeLetters[RandomNumberGenerator.GetInt32(CodeLetters.Length)]).ToArray();
            return new string(letters, 0, 5) + "-" + new string(letters, 5, 5);
        }

        // Recovery codes are long and random: a keyed hash is enough (no slow hash); the key is the password key.
        private string HashOfCode(string code)
        {
            var key = keys.Current ?? throw new InvalidOperationException(keys.Problem);
            var normal = new string(code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
            return key.Id + ":" + Convert.ToBase64String(HMACSHA256.HashData(key.Bytes, Encoding.ASCII.GetBytes("recovery:" + normal)));
        }

        private static string Plain(string key) => new(key.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

        private static string ToBase32(byte[] bytes)
        {
            var text = new StringBuilder();
            int buffer = 0, bits = 0;
            foreach (var b in bytes)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    text.Append(Base32Letters[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
            }
            if (bits > 0)
                text.Append(Base32Letters[(buffer << (5 - bits)) & 31]);
            return text.ToString();
        }

        private static byte[]? FromBase32(string text)
        {
            var bytes = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (var c in text)
            {
                var value = Base32Letters.IndexOf(c);
                if (value < 0)
                    return null;
                buffer = (buffer << 5) | value;
                bits += 5;
                if (bits >= 8)
                {
                    bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                    bits -= 8;
                }
            }
            return bytes.Count == 0 ? null : bytes.ToArray();
        }
    }
}
