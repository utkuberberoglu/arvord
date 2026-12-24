using ArvordAI.Protocol;

namespace ArvordAI
{
    /// <summary>
    /// The app keeps itself the server's version: when the server's app (MachineProtocol.AppPath) is another than its own -
    /// by SHA-256, told in every welcome - the installed service downloads it, checks it, puts it in place of its own file
    /// (the old one kept beside it) and ends; Windows starts the service again with the new file (its recovery setting). A
    /// new version that does not get as far as the server's welcome twice is put back, and that version is not taken again.
    /// Only the installed service updates itself; a copy run from elsewhere (or in development) never does.
    /// </summary>
    internal static class Updater
    {
        private const int MostStarts = 2;
        private static int checking;

        private static string OldExe => Path.Combine(Places.Program, "ArvordAI.old.exe");
        private static string Refused => Path.Combine(Places.Data, "update-refused.txt");
        private static bool Installed => !Places.Dev
            && string.Equals(Environment.ProcessPath, Places.ProgramExe, StringComparison.OrdinalIgnoreCase);

        /// <summary>At start, after an update: counts the start; the third without a welcome puts the old version back.</summary>
        public static void AfterStart()
        {
            if (!Installed || !File.Exists(Places.UpdatePending))
                return;
            try
            {
                var parts = File.ReadAllText(Places.UpdatePending).Split('|');
                var starts = (int.TryParse(parts[0], out var n) ? n : 0) + 1;
                var sha = parts.Length > 1 ? parts[1] : string.Empty;
                if (starts <= MostStarts)
                {
                    File.WriteAllText(Places.UpdatePending, $"{starts}|{sha}");
                    return;
                }
                Log.Write($"The new version did not get going ({starts - 1} starts): the old one comes back.");
                if (File.Exists(OldExe))
                {
                    File.Move(Places.ProgramExe, Places.ProgramExe + ".bad", overwrite: true);
                    File.Move(OldExe, Places.ProgramExe);
                }
                File.WriteAllText(Refused, sha);
                File.Delete(Places.UpdatePending);
                Environment.Exit(1); // Windows starts the service again, with the old file
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"The update's check at start failed: {e.Message}");
            }
        }

        /// <summary>The server welcomed this version: an update went well, its leftovers go.</summary>
        public static void Healthy()
        {
            if (!Installed || !File.Exists(Places.UpdatePending))
                return;
            try
            {
                File.Delete(Places.UpdatePending);
                File.Delete(OldExe);
                File.Delete(Places.ProgramExe + ".bad");
                Log.Write($"Updated to {MachineInfo.AppVersion}.");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"An update's leftovers were not deleted: {e.Message}");
            }
        }

        /// <summary>Takes the server's app when it is another than this one (and not one put back before).</summary>
        public static async Task ConsiderAsync(HttpClient http, string server, string? sha256, CancellationToken stop)
        {
            if (!Installed || string.IsNullOrEmpty(sha256) || Interlocked.Exchange(ref checking, 1) == 1)
                return;
            try
            {
                var own = await Download.Sha256Of(Places.ProgramExe, stop);
                if (own == sha256 || (File.Exists(Refused) && File.ReadAllText(Refused).Trim() == sha256))
                    return;
                Log.Write($"The server has another version of the app ({sha256[..12]}…): downloading it.");
                Directory.CreateDirectory(Places.Downloads);
                var downloaded = Path.Combine(Places.Downloads, "ArvordAI.new.exe");
                await Download.FileAsync(http, server.TrimEnd('/') + MachineProtocol.AppPath, downloaded, sha256, (_, _) => { }, stop);
                File.Delete(OldExe);
                File.Move(Places.ProgramExe, OldExe); // a running program's file can be renamed, not deleted
                try
                {
                    File.Move(downloaded, Places.ProgramExe);
                }
                catch
                {
                    File.Move(OldExe, Places.ProgramExe); // never left without a program
                    throw;
                }
                File.WriteAllText(Places.UpdatePending, $"0|{sha256}");
                Log.Write("The new version is in place: the service starts again with it.");
                Environment.Exit(1); // Windows starts the service again (its recovery setting), with the new file
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Log.Write($"The update failed; it is tried again with the next welcome: {e.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref checking, 0);
            }
        }
    }
}
