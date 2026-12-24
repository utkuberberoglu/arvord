using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ArvordAI
{
    /// <summary>
    /// Where the app keeps things. Installed: the program in Program Files, its data in ProgramData\ArvordAI (the service's;
    /// people may read its state and logs, its key is in a folder only the service and administrators can open). In
    /// development (--dev) everything is the signed-in person's own (LocalAppData\ArvordAI-dev) and nothing is installed.
    /// </summary>
    internal static class Places
    {
        public const string ServiceName = "ArvordAI";
        public const string ServiceAccount = @"NT SERVICE\ArvordAI";

        /// <summary>--dev: the agent runs inside the window, as the person, against any server (a development machine).</summary>
        public static bool Dev { get; set; }

        public static string Program => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ArvordAI");
        public static string ProgramExe => Path.Combine(Program, "ArvordAI.exe");
        public static string Data => Dev
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ArvordAI-dev")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ArvordAI");
        public static string Config => Path.Combine(Data, "config.json");
        public static string Secret => Path.Combine(Data, "secret");
        public static string Key => Path.Combine(Secret, "machine.key");
        public static string Status => Path.Combine(Data, "status.json");
        public static string Logs => Path.Combine(Data, "logs");
        public static string Ollama => Path.Combine(Data, "ollama");
        public static string Models => Path.Combine(Data, "models");
        public static string Downloads => Path.Combine(Data, "downloads");
        /// <summary>The window's requests to the service (Requests): only administrators and the service write here.</summary>
        public static string Requests => Path.Combine(Data, "requests");
        /// <summary>What the elevated installer says to the window that started it (a sentence; "ok" when it worked).</summary>
        public static string InstallResult => Path.Combine(Data, "install-result.txt");
        public static string UpdatePending => Path.Combine(Data, "update-pending.txt");
        public static string StartMenuLink =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Arvord AI.lnk");
    }

    /// <summary>
    /// Which server this computer belongs to, and its Id there (the key is kept apart, sealed); and the company's language the
    /// server said last (Texts; null: English - a config written before 2026-12-06 has none).
    /// </summary>
    internal sealed record Config(string Server, Guid MachineId, string? Language = null);

    internal static class Settings
    {
        private static readonly byte[] Entropy = "Arvord AI machine key"u8.ToArray();

        public static Config? Load()
        {
            try
            {
                return File.Exists(Places.Config) ? JsonSerializer.Deserialize<Config>(File.ReadAllText(Places.Config)) : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }

        public static void Save(Config config)
        {
            Directory.CreateDirectory(Places.Data);
            File.WriteAllText(Places.Config, JsonSerializer.Serialize(config));
        }

        /// <summary>The computer's key: sealed with Windows' own protection (DPAPI) for this machine, or this person in development.</summary>
        public static string? Key()
        {
            try
            {
                return File.Exists(Places.Key)
                    ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Places.Key), Entropy, Scope))
                    : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
            {
                return null;
            }
        }

        public static void SaveKey(string key)
        {
            Directory.CreateDirectory(Places.Secret);
            File.WriteAllBytes(Places.Key, ProtectedData.Protect(Encoding.UTF8.GetBytes(key), Entropy, Scope));
        }

        /// <summary>The computer no longer belongs to a server: its key and its server go.</summary>
        public static void Forget()
        {
            foreach (var file in new[] { Places.Key, Places.Config })
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Log.Write($"Could not delete {file}: {e.Message}");
                }
            }
        }

        private static DataProtectionScope Scope => Places.Dev ? DataProtectionScope.CurrentUser : DataProtectionScope.LocalMachine;
    }

    /// <summary>The app's log: a file a day in Logs, the last 7 days kept. Writing it never stops the work.</summary>
    internal static class Log
    {
        private static readonly Lock Gate = new();
        private const int KeepDays = 7;

        public static void Write(string text)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Places.Logs);
                    File.AppendAllText(Path.Combine(Places.Logs, $"arvord-ai-{DateTime.Now:yyyy-MM-dd}.log"),
                        $"{DateTime.Now:HH:mm:ss} {text}{Environment.NewLine}");
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // the window, as a person, may not write here: the service does
            }
        }

        public static void Prune()
        {
            try
            {
                if (!Directory.Exists(Places.Logs))
                    return;
                foreach (var file in Directory.GetFiles(Places.Logs, "*.log"))
                    if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeepDays))
                        File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Write($"Old logs were not deleted: {e.Message}");
            }
        }

        /// <summary>The last lines of a log file (what went wrong, for a sentence).</summary>
        public static string Tail(string file, int lines)
        {
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                var all = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
                return string.Join(" / ", all.TakeLast(lines).Select(l => l.Trim()));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return string.Empty;
            }
        }
    }
}
