using App.Application.Features.Auth;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The installation's password key (pepper; IAuthKeys): Auth:Pepper when the customer gives it (an environment variable,
    /// their own vault), otherwise App_Data/auth.key - made once, at the first start when nobody has a password yet, readable
    /// only by the account the API runs as and the administrators. Not tied to the machine (no DPAPI): a server moved with
    /// its App_Data keeps every password. It is backed up apart from the database - the two together would let someone
    /// guess passwords offline. Never made again while passwords exist: a new key would silently break them all, so a
    /// missing file is logged as an error and nobody signs in until it is put back.
    /// </summary>
    public sealed class AuthKeyFile(IWebHostEnvironment environment, IOptions<AuthOption> options, ILogger<AuthKeyFile> logger) : IAuthKeys
    {
        private const string KeyId = "k1";
        private const int KeyBytes = 32;
        private AuthKey? current;

        public AuthKey? Current => current;

        public AuthKey? Find(string id) => current is not null && id == current.Id ? current : null;

        public string? Problem { get; private set; } = "The password key is not loaded yet.";

        private string FilePath => Path.Combine(environment.ContentRootPath, "App_Data", "auth.key");

        /// <summary>Reads the key, or makes it when no password exists yet (StartupChecks, once at start).</summary>
        public void Load(bool passwordsExist)
        {
            if (options.Value.Pepper is { Length: > 0 } given)
            {
                Use(Parse(given), "The password key in Auth:Pepper is not 32 bytes of hex or base64.");
                return;
            }
            if (File.Exists(FilePath))
            {
                Use(Parse(File.ReadAllText(FilePath)), $"The password key file ({FilePath}) is damaged: put it back from its backup.");
                return;
            }
            if (passwordsExist)
            {
                Problem = $"The password key file ({FilePath}) is missing but passwords exist: put it back from its backup (or give it as "
                    + "Auth__Pepper). Nobody can sign in until then.";
                logger.LogError("{Problem}", Problem);
                return;
            }
            var bytes = RandomNumberGenerator.GetBytes(KeyBytes);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, Convert.ToHexString(bytes).ToLowerInvariant());
            KeepPrivate(FilePath);
            Use(bytes, null);
            logger.LogWarning("Sign-in: the password key was made ({File}). Back it up, apart from the database backups.", FilePath);
        }

        private void Use(byte[]? bytes, string? problem)
        {
            if (bytes is null)
            {
                Problem = problem;
                logger.LogError("{Problem}", Problem);
                return;
            }
            current = new AuthKey(KeyId, bytes);
            Problem = null;
        }

        private static byte[]? Parse(string text)
        {
            text = text.Trim();
            try
            {
                var bytes = text.Length == KeyBytes * 2 && text.All(Uri.IsHexDigit) ? Convert.FromHexString(text) : Convert.FromBase64String(text);
                return bytes.Length == KeyBytes ? bytes : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        // Only the API's own account (and the machine's administrators) may read it.
        private void KeepPrivate(string path)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    var security = new FileSecurity();
                    security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
                    foreach (var who in new[] { WindowsIdentity.GetCurrent().User, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                                 new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) })
                        if (who is not null)
                            security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, AccessControlType.Allow));
                    new FileInfo(path).SetAccessControl(security);
                }
                else
                    File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Sign-in: the password key file's permissions could not be narrowed; allow only the API's account to read {File}.", path);
            }
        }
    }
}
