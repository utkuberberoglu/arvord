using App.Application.Features.Designer;
using System.Diagnostics;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Development only: the code editors installed on this machine (the designer runs on the
    /// developer's machine, where the API also runs), and opening a file in one of them.
    ///   - Visual Studio: found with vswhere (the installer's own locator); "devenv /Edit" opens the
    ///     file in the running instance, or starts one.
    ///   - VS Code: its usual install folders; the file opens in the last window.
    /// Found once at start; an editor installed later shows up after a restart.
    /// </summary>
    public sealed class CodeEditors : ICodeEditors
    {
        public const string VisualStudio = "Visual Studio";
        public const string VsCode = "VS Code";

        // Each editor's command line for a file, at a line when one is given.
        private readonly Dictionary<string, (string Program, Func<string, int?, string> Arguments)> editors = new();

        public CodeEditors()
        {
            if (FindVisualStudio() is string devenv)
                editors[VisualStudio] = (devenv, (file, line) => $"/Edit \"{file}\"" + (line is int at ? $" /Command \"Edit.GoTo {at}\"" : ""));
            if (FindVsCode() is string code)
                editors[VsCode] = (code, (file, line) => line is int at ? $"--reuse-window --goto \"{file}:{at}\"" : $"--reuse-window \"{file}\"");
        }

        public IReadOnlyList<string> Available => editors.Keys.ToList();

        public string? Open(string editor, string file, int? line = null)
        {
            if (!editors.TryGetValue(editor, out var found))
                return App.Application.Texts.Text.Of("processCode.editorNotFound", new { editor });
            try
            {
                Process.Start(new ProcessStartInfo(found.Program, found.Arguments(file, line)) { UseShellExecute = false });
                return null;
            }
            catch (Exception exception)
            {
                return App.Application.Texts.Text.Of("processCode.editorNotStarted", new { editor, error = exception.Message });
            }
        }

        private static string? FindVisualStudio()
        {
            var vswhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Microsoft Visual Studio", "Installer", "vswhere.exe");
            if (!File.Exists(vswhere))
                return null;
            try
            {
                using var process = Process.Start(new ProcessStartInfo(vswhere, "-latest -property productPath")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                var path = process?.StandardOutput.ReadToEnd().Trim();
                process?.WaitForExit(5000);
                return !string.IsNullOrEmpty(path) && File.Exists(path) ? path : null;
            }
            catch
            {
                return null;
            }
        }

        private static string? FindVsCode() =>
            new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe")
            }.FirstOrDefault(File.Exists);
    }
}
