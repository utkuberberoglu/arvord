using App.Application.Features.Installation;
using System.Text.Json;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// What the installation report remembers between starts (IInstallationState): App_Data/installation-report.json, one
    /// small file - the month last tried and the newest version Arvord told of (no table, user decision 2026-11-19). It is
    /// written whole to a temporary file and moved over the old one, so a stop half way never leaves half a file.
    /// </summary>
    public sealed class InstallationStateFile(IWebHostEnvironment environment) : IInstallationState
    {
        private static readonly InstallationState Empty = new(null, null);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private string FilePath => Path.Combine(environment.ContentRootPath, "App_Data", "installation-report.json");

        public InstallationState Read()
        {
            try
            {
                return File.Exists(FilePath) ? JsonSerializer.Deserialize<InstallationState>(File.ReadAllText(FilePath), Json) ?? Empty : Empty;
            }
            catch (Exception)
            {
                return Empty; // as if never tried: the reporter writes it again, and reads it back, before it sends
            }
        }

        public void Write(InstallationState state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(state, Json));
            File.Move(temporary, FilePath, overwrite: true);
        }
    }
}
