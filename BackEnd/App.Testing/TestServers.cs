using Microsoft.Extensions.Configuration;

namespace App.Testing
{
    /// <summary>
    /// The database servers the tests may use, one per engine, as a connection to that server - its database name is
    /// never used: the tests make a scratch database of their own there (ScratchDatabase) and drop it at the end.
    /// From, first found: the environment (Tests__SqlServer, Tests__PostgreSql; release/test.ps1 sets them), the API's
    /// appsettings.json "Tests" section, and the API's own Database:Engine + ConnectionStrings:Database (the server the
    /// product runs on). Tests__Engines (e.g. "PostgreSql") runs only those named.
    /// </summary>
    public static class TestServers
    {
        public static readonly IReadOnlyList<string> Engines = ["SqlServer", "PostgreSql"];

        private static readonly Lazy<Dictionary<string, string>> Servers = new(Read);

        /// <summary>The server connection for the engine, or null when the tests have none (its tests are skipped).</summary>
        public static string? For(string engine) => Servers.Value.GetValueOrDefault(engine);

        /// <summary>Why an engine's tests do not run (null: they do).</summary>
        public static string? WhyNot(string engine) => For(engine) is not null ? null
            : $"No {engine} server for the tests: set Tests:{engine} in BackEnd/WebApp.API/appsettings.json (or the Tests__{engine} "
              + "environment variable) to a connection the tests may create a database with.";

        private static Dictionary<string, string> Read()
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var file = ApiSettingsFile();
            var settings = file is null ? null : new ConfigurationBuilder().AddJsonFile(file, optional: true).Build();
            foreach (var engine in Engines)
                if ((Environment.GetEnvironmentVariable($"Tests__{engine}") ?? settings?[$"Tests:{engine}"]) is { Length: > 0 } given)
                    found[engine] = given;
            if (settings is not null)
            {
                var engine = Engines.FirstOrDefault(e => e.Equals(settings["Database:Engine"] ?? "SqlServer", StringComparison.OrdinalIgnoreCase));
                var connection = settings["ConnectionStrings:Database"] ?? settings["ConnectionStrings:SqlServer"];
                if (engine is not null && !found.ContainsKey(engine) && !string.IsNullOrWhiteSpace(connection))
                    found[engine] = connection;
            }
            if (Environment.GetEnvironmentVariable("Tests__Engines") is { Length: > 0 } only)
            {
                var wanted = only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var engine in found.Keys.ToList())
                    if (!wanted.Contains(engine, StringComparer.OrdinalIgnoreCase))
                        found.Remove(engine);
            }
            return found;
        }

        /// <summary>The API's settings file, found upwards from the tests' folder (BackEnd/WebApp.API/appsettings.json).</summary>
        public static string? ApiSettingsFile() => Upwards(Path.Combine("WebApp.API", "appsettings.json"));

        /// <summary>The FrontEnd folder (for the web pages and the screen tests), found upwards from the tests' folder.</summary>
        public static string? FrontEndFolder() =>
            Upwards(Path.Combine("FrontEnd", "index.html")) is string file ? Path.GetDirectoryName(file) : null;

        // From the installation's folder when it is given (Tests__Root: release/test.ps1 builds the tests outside it), else
        // upwards from the tests' own folder.
        private static string? Upwards(string relative)
        {
            var starts = new[] { Environment.GetEnvironmentVariable("Tests__Root"), AppContext.BaseDirectory }.Where(s => !string.IsNullOrWhiteSpace(s));
            foreach (var start in starts)
                for (var folder = new DirectoryInfo(start!); folder is not null; folder = folder.Parent)
                    foreach (var candidate in new[] { Path.Combine(folder.FullName, relative), Path.Combine(folder.FullName, "BackEnd", relative) })
                        if (File.Exists(candidate))
                            return candidate;
            return null;
        }
    }
}
