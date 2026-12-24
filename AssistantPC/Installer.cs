using ArvordAI.Protocol;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.ServiceProcess;

namespace ArvordAI
{
    /// <summary>
    /// Installing and removing (run elevated by the window: --install "code", --uninstall). Install: the code is turned
    /// into this computer's key on the server first (nothing is installed when it is refused), then the program goes to
    /// Program Files, the key and the server's address to ProgramData (the key sealed, in a folder only the service and
    /// administrators open), and a Windows service is made that starts with the computer, as its own account (not an
    /// administrator), restarted by Windows when it stops. What happened is written to InstallResult for the window.
    /// </summary>
    internal static class Installer
    {
        public const string Ok = "ok";
        // Well-known accounts by their SIDs (their names differ by Windows' language).
        private const string System = "*S-1-5-18", Administrators = "*S-1-5-32-544", Users = "*S-1-5-32-545";
        private static readonly TimeSpan ServiceWait = TimeSpan.FromSeconds(30);

        public static int Install(string code)
        {
            try
            {
                Directory.CreateDirectory(Places.Data);
                Log.Write($"Installing Arvord AI {MachineInfo.AppVersion}.");
                Texts.Use(Settings.Load()?.Language); // an earlier install's language; the server says it again below
                if (MachineProtocol.ReadCode(code) is not { } read)
                    return Done(Texts.Of("notACode"));

                // The code first: nothing on this computer changes when the server refuses it.
                var pairing = Pair(read.Address, read.Sealed);
                if (pairing.Problem is not null)
                    return Done(pairing.Problem);

                // An earlier install's files take their folder's permissions again (one left without any could not be read or
                // written: the 2026-11-07 first version's), so its pairing can leave that server's page and nothing below is refused.
                StopService();
                Reset(Places.Data);
                if (Settings.Load() is { } before && Settings.Key() is { } beforeKey && before.MachineId != pairing.Answer!.MachineId)
                    Leave(before, beforeKey);

                Directory.CreateDirectory(Places.Program);
                if (!string.Equals(Environment.ProcessPath, Places.ProgramExe, StringComparison.OrdinalIgnoreCase))
                    File.Copy(Environment.ProcessPath!, Places.ProgramExe, overwrite: true);
                Texts.Use(pairing.Answer!.Language);
                Settings.Save(new Config(read.Address, pairing.Answer.MachineId, pairing.Answer.Language));
                Settings.SaveKey(pairing.Answer.Key);
                File.Delete(Places.Status); // the last computer's state, if there was one

                MakeService();
                // Now that the service's account exists, its folders are its own. Only the folders get permissions; their
                // files and subfolders take them from the folder (a permission meant for a folder fails on a file and would
                // leave the file with none).
                Run("icacls.exe", Places.Data, "/inheritance:r", "/grant:r", $"{System}:(OI)(CI)F", $"{Administrators}:(OI)(CI)F",
                    $"{Places.ServiceAccount}:(OI)(CI)M", $"{Users}:(OI)(CI)RX", "/Q");
                Inherit(Places.Data);
                Run("icacls.exe", Places.Secret, "/inheritance:r", "/grant:r", $"{System}:(OI)(CI)F", $"{Administrators}:(OI)(CI)F",
                    $"{Places.ServiceAccount}:(OI)(CI)M", "/Q");
                Inherit(Places.Secret);
                Run("icacls.exe", Places.Program, "/grant", $"{Places.ServiceAccount}:(OI)(CI)M", "/Q");
                Inherit(Places.Program);
                StartMenuLink();

                using var service = new ServiceController(Places.ServiceName);
                service.Start();
                service.WaitForStatus(ServiceControllerStatus.Running, ServiceWait);
                Log.Write($"Installed and connected to {read.Address} as {pairing.Answer.MachineId:N}.");
                return Done(Ok);
            }
            catch (Exception e)
            {
                Log.Write($"Installing failed: {e}");
                return Done(Texts.Of("installFailed", new { problem = e.Message }));
            }
        }

        public static int Uninstall()
        {
            try
            {
                Log.Write("Removing Arvord AI from this computer.");
                var config = Settings.Load();
                var key = Settings.Key();
                StopService();
                if (config is not null && key is not null)
                    Leave(config, key);
                Run("sc.exe", "delete", Places.ServiceName);
                Delete(Places.StartMenuLink);
                DeleteFolder(Places.Data);
                DeleteFolder(Places.Program);
                return 0; // the window learns it by the exit code: the data folder, where results go, is gone
            }
            catch (Exception e)
            {
                Log.Write($"Removing failed: {e}");
                return 1;
            }
        }

        // The code becomes this computer's Id and key on the server; the problem in the server's own words.
        internal static (MachinePairAnswer? Answer, string? Problem) Pair(string server, string sealedPart)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            try
            {
                using var response = http.PostAsJsonAsync(server.TrimEnd('/') + MachineProtocol.PairPath,
                    new MachinePairRequest(sealedPart, Environment.MachineName), MachineProtocol.Json).GetAwaiter().GetResult();
                if (response.IsSuccessStatusCode
                    && response.Content.ReadFromJsonAsync<MachinePairAnswer>(MachineProtocol.Json).GetAwaiter().GetResult() is { } answer)
                    return (answer, null);
                var refusal = TryRead<MachineRefusal>(response);
                return (null, refusal?.Problem ?? Texts.Of("codeRefusedStatus", new { status = (int)response.StatusCode }));
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                return (null, Texts.Of("cannotReachServer", new { server, problem = Innermost(e) }));
            }
        }

        // Tells the server this computer leaves (best effort: the administrators can remove it there too).
        internal static void Leave(Config config, string key)
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                using var request = new HttpRequestMessage(HttpMethod.Post, config.Server.TrimEnd('/') + MachineProtocol.LeavePath);
                request.Headers.TryAddWithoutValidation("Authorization", MachineProtocol.AuthorizationOf(config.MachineId, key));
                using var response = http.Send(request);
                Log.Write($"The server was told this computer leaves ({(int)response.StatusCode}).");
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                Log.Write($"The server was not told this computer leaves: {e.Message}");
            }
        }

        private static void MakeService()
        {
            var command = $"\"{Places.ProgramExe}\" --service";
            if (ServiceExists())
                Run("sc.exe", "config", Places.ServiceName, "binPath=", command, "start=", "delayed-auto", "obj=", Places.ServiceAccount);
            else
                Run("sc.exe", "create", Places.ServiceName, "binPath=", command, "start=", "delayed-auto", "obj=", Places.ServiceAccount,
                    "DisplayName=", "Arvord AI");
            Run("sc.exe", "description", Places.ServiceName, "Runs the Arvord assistant's model and connects it to your Arvord server.");
            // Windows starts it again when it stops: after a crash, and after the app put its new version in place.
            Run("sc.exe", "failure", Places.ServiceName, "reset=", "86400", "actions=", "restart/10000/restart/10000/restart/60000");
            Run("sc.exe", "failureflag", Places.ServiceName, "1");
        }

        // A folder and all in it take the permissions of the folder above again (an administrator may, as the files' owner).
        private static void Reset(string folder)
        {
            if (Directory.Exists(folder))
                RunTolerant("icacls.exe", folder, "/reset", "/T", "/C", "/Q");
        }

        // What is in a folder takes the folder's permissions (the folder keeps its own).
        private static void Inherit(string folder)
        {
            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                RunTolerant("icacls.exe", Path.Combine(folder, "*"), "/reset", "/T", "/C", "/Q");
        }

        private static void RunTolerant(string program, params string[] arguments)
        {
            try
            {
                Run(program, arguments);
            }
            catch (IOException e)
            {
                Log.Write($"Went on although {e.Message}");
            }
        }

        private static bool ServiceExists() => ServiceController.GetServices().Any(s => s.ServiceName == Places.ServiceName);

        private static void StopService()
        {
            if (!ServiceExists())
                return;
            using var service = new ServiceController(Places.ServiceName);
            if (service.Status is ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending)
            {
                service.WaitForStatus(ServiceControllerStatus.Stopped, ServiceWait);
                return;
            }
            service.Stop();
            service.WaitForStatus(ServiceControllerStatus.Stopped, ServiceWait);
        }

        // A shortcut in the Start menu, for everyone: the window, to see how it is doing (Windows' own shell object).
        private static void StartMenuLink()
        {
            try
            {
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType is null)
                    return;
                dynamic shell = Activator.CreateInstance(shellType)!;
                var link = shell.CreateShortcut(Places.StartMenuLink);
                link.TargetPath = Places.ProgramExe;
                link.Description = "See how the Arvord assistant's computer is doing";
                link.Save();
            }
            catch (Exception e) when (e is COMException or InvalidOperationException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                Log.Write($"The Start menu's shortcut was not made: {e.Message}");
            }
        }

        private static void Run(string program, params string[] arguments)
        {
            var start = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in arguments)
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new IOException($"{program} did not start.");
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new IOException($"{program} {arguments.FirstOrDefault()} failed ({process.ExitCode}): {output.Trim()}");
        }

        private static void Delete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                DeleteAtRestart(file);
            }
        }

        // A folder and what is in it; what is in use now (this program, while its window is open) goes at the next restart.
        private static void DeleteFolder(string folder)
        {
            if (!Directory.Exists(folder))
                return;
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                Delete(file);
            foreach (var directory in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).Append(folder))
            {
                try
                {
                    Directory.Delete(directory);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    DeleteAtRestart(directory);
                }
            }
        }

        private static void DeleteAtRestart(string path)
        {
            const int DelayUntilReboot = 0x4;
            MoveFileEx(path, null, DelayUntilReboot);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string existing, string? replacement, int flags);

        private static T? TryRead<T>(HttpResponseMessage response) where T : class
        {
            try
            {
                return response.Content.ReadFromJsonAsync<T>(MachineProtocol.Json).GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Innermost(Exception e)
        {
            while (e.InnerException is not null)
                e = e.InnerException;
            var text = e.Message.Trim();
            return text.EndsWith('.') ? text : text + ".";
        }

        private static int Done(string result)
        {
            try
            {
                Directory.CreateDirectory(Places.Data);
                File.WriteAllText(Places.InstallResult, result);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"The result was not written for the window: {e.Message}");
            }
            if (result != Ok)
                Log.Write(result);
            return result == Ok ? 0 : 1;
        }
    }
}
