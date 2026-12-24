using App.Application.Texts;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace App.Application.Features.Auth
{
    /// <summary>What a password check found: wrong, right, or right but made with an old key or fewer rounds (rehash it).</summary>
    public enum PasswordCheck
    {
        Wrong,
        Right,
        RightButOld
    }

    /// <summary>
    /// The one place a password is hashed and checked (user decision 2026-10-27: our own code on .NET's primitives, no
    /// package). A hash is PBKDF2-HMAC-SHA512 over HMAC-SHA256(password key, password) with a random salt per person,
    /// written as "v1$&lt;key id&gt;$&lt;rounds&gt;$&lt;salt&gt;$&lt;hash&gt;" so that the key and the rounds can change later: an old
    /// hash still checks, and is made again at the next sign-in. Compared in constant time; a check against no hash
    /// costs the same time as a real one, so the answer does not tell whether the person exists.
    /// </summary>
    public interface IPasswords
    {
        /// <summary>A new hash (throws when the password key is missing - IAuthKeys.Problem).</summary>
        string Hash(string password);

        PasswordCheck Verify(string? hash, string password);

        /// <summary>Why the password cannot be used (too short, the e-mail itself), in a sentence; null when it can.</summary>
        string? ProblemOf(string password, string email);

        /// <summary>The shortest password taken (Auth:MinPasswordLength, never under 8): the pages say it before one is typed.</summary>
        int MinLength { get; }
    }

    public sealed class Passwords(IAuthKeys keys, IOptions<AuthOption> options) : IPasswords
    {
        private const string Format = "v1";
        private const int SaltBytes = 16;
        private const int HashBytes = 32;

        public string Hash(string password)
        {
            var key = keys.Current ?? throw new InvalidOperationException(keys.Problem);
            var rounds = Rounds;
            var salt = RandomNumberGenerator.GetBytes(SaltBytes);
            var hash = Derive(key, password, salt, rounds);
            return string.Join('$', Format, key.Id, rounds.ToString(CultureInfo.InvariantCulture),
                Convert.ToBase64String(salt), Convert.ToBase64String(hash));
        }

        public PasswordCheck Verify(string? hash, string password)
        {
            var parts = hash?.Split('$');
            if (parts is not [Format, var keyId, var roundsText, var saltText, var hashText]
                || !int.TryParse(roundsText, NumberStyles.None, CultureInfo.InvariantCulture, out var rounds) || rounds < 1
                || keys.Find(keyId) is not { } key
                || !TryBase64(saltText, out var salt) || !TryBase64(hashText, out var expected))
            {
                Waste(password);
                return PasswordCheck.Wrong;
            }
            var actual = Derive(key, password, salt, rounds);
            if (!CryptographicOperations.FixedTimeEquals(actual, expected))
                return PasswordCheck.Wrong;
            return key.Id != keys.Current?.Id || rounds < Rounds ? PasswordCheck.RightButOld : PasswordCheck.Right;
        }

        public int MinLength => Math.Max(8, options.Value.MinPasswordLength);

        public string? ProblemOf(string password, string email)
        {
            var min = MinLength;
            if (string.IsNullOrEmpty(password) || password.Length < min)
                return Text.Of("auth.passwordTooShort", new { min });
            if (password.Length > 256)
                return Text.Of("auth.passwordTooLong");
            if (string.Equals(password.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase))
                return Text.Of("auth.passwordIsEmail");
            return null;
        }

        private int Rounds => Math.Max(100_000, options.Value.PasswordIterations);

        // The pepper first (HMAC with the key outside the database), then the slow part.
        private static byte[] Derive(AuthKey key, string password, byte[] salt, int rounds)
        {
            var peppered = HMACSHA256.HashData(key.Bytes, Encoding.UTF8.GetBytes(password));
            return Rfc2898DeriveBytes.Pbkdf2(peppered, salt, rounds, HashAlgorithmName.SHA512, HashBytes);
        }

        // The same work as a real check, for a person without a (readable) hash.
        private void Waste(string password) =>
            Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), RandomNumberGenerator.GetBytes(SaltBytes), Rounds, HashAlgorithmName.SHA512, HashBytes);

        private static bool TryBase64(string text, out byte[] bytes)
        {
            try
            {
                bytes = Convert.FromBase64String(text);
                return bytes.Length > 0;
            }
            catch (FormatException)
            {
                bytes = [];
                return false;
            }
        }
    }
}
