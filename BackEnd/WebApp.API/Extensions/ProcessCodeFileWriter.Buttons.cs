using App.Application.Features.Designer;
using App.Domain.Entities;

namespace CleanApp.API.Extensions
{
    // ---- Buttons that start another process (2026-12-05): a list's row buttons, a page's start buttons (ButtonCode) -------------------
    public sealed partial class ProcessCodeFileWriter
    {
        public ProcessButtons Buttons(TemplateWorkflow design)
        {
            if (FindProcess(design.Id) is not { } process)
                return new ProcessButtons([], null, []);
            var commands = new List<CommandButtons>();
            foreach (var file in ProcessFiles(process))
            {
                var text = File.ReadAllText(file);
                if (text.Contains("Command(", StringComparison.Ordinal)) // no command in it: not read by the parser
                    commands.AddRange(ButtonCode.Commands(text, file, Shown(file)));
            }
            var start = ButtonCode.StartButtons(File.ReadAllText(process.File), design.Id, process.File, Shown(process.File));
            return new ProcessButtons(commands, start?.Namespace ?? process.Namespace, start?.Buttons ?? []);
        }

        public string? AddRowButton(TemplateWorkflow design, string command, string attribute, Func<string, string>? record)
        {
            if (FindProcess(design.Id) is not { } process)
                return App.Application.Texts.Text.Of("processCode.noCodeYet");
            foreach (var file in ProcessFiles(process))
            {
                var text = File.ReadAllText(file);
                if (!text.Contains("Command(", StringComparison.Ordinal)
                    || !ButtonCode.Commands(text, file, Shown(file)).Any(c => c.Name.Equals(command, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var (next, error) = ButtonCode.AddRowButton(text, command, attribute, record, Shown(file));
                return next is null ? error : WriteCompiling(file, next);
            }
            return App.Application.Texts.Text.Of("processCode.commandNotFound", new { name = command });
        }

        public string? AddStartButton(TemplateWorkflow design, string attribute)
        {
            var process = FindProcess(design.Id) ?? CreateProcess(design);
            var (next, error) = ButtonCode.AddStartButton(File.ReadAllText(process.File), design.Id, attribute, Shown(process.File));
            return next is null ? error : WriteCompiling(process.File, next);
        }

        public string? RemoveButton(TemplateWorkflow design, string? command, string label)
        {
            var buttons = Buttons(design);
            var line = command is null
                ? buttons.StartButtons.FirstOrDefault(b => b.Label == label)
                : buttons.Commands.Where(c => c.Name.Equals(command, StringComparison.OrdinalIgnoreCase)).SelectMany(c => c.Buttons).FirstOrDefault(b => b.Label == label);
            if (line is null)
                return App.Application.Texts.Text.Of("processCode.buttonNotFound", new { label });
            var (next, error) = ButtonCode.Remove(File.ReadAllText(line.Path), command, design.Id, label, line.Shown);
            if (next is null)
                return error;
            Rewrite(line.Path, next); // an attribute line taken out: nothing else changes
            return null;
        }

        public ProcessClassNames? NamesOf(TemplateWorkflow design) =>
            FindProcess(design.Id) is { } process ? new ProcessClassNames(process.Namespace, process.ClassName, process.FormName, string.Empty) : null;

        // ---- "Edit list…" (2026-12-06): a list's command read back and its body written again (ListCode) ----------------------------

        public (ListQuery? List, string? Problem) ListOf(TemplateWorkflow design, string command)
        {
            if (FindProcess(design.Id) is not { } process)
                return (null, null);
            foreach (var file in ProcessFiles(process))
            {
                var text = File.ReadAllText(file);
                if (!text.Contains("Command(", StringComparison.Ordinal)) // no command in it: not read by the parser
                    continue;
                var found = ListCode.Read(text, command, file, Shown(file));
                if (found.List is not null || found.Problem is not null)
                    return found;
            }
            return (null, null);
        }

        public string? ReplaceList(ListQuery list, string body)
        {
            if (!IsProcessFile(list.Path))
                return App.Application.Texts.Text.Of("processCode.listCodeNotFound", new { list = list.Command });
            var (next, error) = ListCode.Replace(File.ReadAllText(list.Path), list, body);
            return next is null ? error : WriteCompiling(list.Path, next, App.Application.Texts.Text.Of("processCode.theListsChange"));
        }

        // The process's own C# files (its folder).
        private IEnumerable<string> ProcessFiles(ProcessCode process) =>
            SourceFiles().Where(f => f.StartsWith(process.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

        // A file's new text, written (its byte order mark kept) only when it brings no error into the process code (what: the change).
        private string? WriteCompiling(string file, string text, string? what = null)
        {
            var errors = ButtonCode.NewErrors(SourceFiles().ToList(), file, text, Shown);
            if (errors.Count > 0)
                return App.Application.Texts.Text.Of("processCode.wouldNotCompile", new { what = what ?? App.Application.Texts.Text.Of("processCode.theButton"), errors = string.Join("; ", errors.Take(3)) });
            Rewrite(file, text);
            return null;
        }
    }
}
