using App.Application.Features.Auth;
using System.Security.Cryptography;
using System.Text;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The setup code of a new installation (ISetupGate, owner's decision 2026-12-10). While nobody is an administrator, each
    /// start makes a new one-time code (SignIn.RunSignInChecks) and writes it, with the setup page's address, to the log and
    /// to App_Data/setup-code.txt; the setup page asks for it, so only someone who can read the server's files or its log
    /// makes the first administrator - not whoever reaches the page first. Placing the administrator closes it and deletes
    /// the file. It lives in this server's memory: during setup one server runs.
    /// </summary>
    public sealed class SetupCode(string contentRoot) : ISetupGate
    {
        // 32 letters and digits without the ones read alike (0/O, 1/I): twelve of them are 60 bits.
        private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int Length = 12;
        private volatile string? code;

        /// <summary>This start's code (null: setup is not open); written as Shown says.</summary>
        public string? Code => code;

        public bool IsOpen => code is not null;

        public string FilePath => Path.Combine(contentRoot, "App_Data", "setup-code.txt");

        /// <summary>A new code for this start (nobody is an administrator).</summary>
        public void Open() => code = new string(RandomNumberGenerator.GetItems<char>(Letters, Length));

        public bool Matches(string? typed)
        {
            var current = code;
            if (current is null || typed is null)
                return false;
            var normal = new string(typed.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(normal), Encoding.UTF8.GetBytes(current));
        }

        public void Close()
        {
            code = null;
            try
            {
                if (File.Exists(FilePath))
                    File.Delete(FilePath);
            }
            catch (IOException)
            {
                // the code no longer works whether the file goes or not
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        /// <summary>The code in groups of four ("ABCD-EFGH-JKLM"), as the file and the log show it; Matches takes it with or without the dashes.</summary>
        public static string Shown(string code) => string.Join("-", code.Chunk(4).Select(part => new string(part)));
    }
}
