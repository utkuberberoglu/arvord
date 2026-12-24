using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.KindLists;
using App.Tests.Code.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Net;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// "Add a row button…" and "Add a start button…" in the page designer (2026-12-05; docs/processes/commands-and-lists.md "Buttons
    /// from the Page designer"): a row button is a [RowAction] line under the list's command - which is marked ReadOnly and whose rows
    /// get the record a Dropdown is filled with, only while its query is as the designer wrote it -, a start button a [StartButton] line
    /// under the process class's attributes; both read back with their lines and taken out as written, the rest of the file as it was.
    /// Refused in a sentence, nothing written: a label the list has, a field the started form does not have, a process whose code does
    /// not run, the row's record into a field that is not a Dropdown, a record for a query changed by hand (with the line to add), a
    /// button line changed by hand. On a host whose designers write code (CodeWritingHosts); the code written compiles.
    /// </summary>
    public sealed class ButtonWriteTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        private static Task<Answer<PageDesignDto>> AddRowAsync(Person admin, ProcessDesign process, string command, AddButtonRequest request) =>
            admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/{command}/Buttons", request);

        private static Task<Answer<PageDesignDto>> RemoveAsync(Person admin, ProcessDesign process, string? command, string label) =>
            admin.Api.Delete<PageDesignDto>($"api/PageDesign/{process.Id}/{(command is null ? "StartButtons" : $"Lists/{command}/Buttons")}?label={Uri.EscapeDataString(label)}");

        private static async Task<string> ListAsync(ApiHost host, Person admin, ProcessDesign process, string command)
        {
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Lists",
                new AddListRequest(nameof(AbsenceKind), command, ["Name", "Days"], null, false, null, null))).Ok();
            return Directory.EnumerateFiles(host.ProcessCodeFolder!, char.ToUpperInvariant(command[0]) + command[1..] + ".cs", SearchOption.AllDirectories).Single();
        }

        private static List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();

        // The line under another, with the same indentation.
        private static void Under(string path, string above, string line)
        {
            var lines = File.ReadAllLines(path);
            var at = Array.FindIndex(lines, l => l.Trim() == above);
            Assert.True(at >= 0, $"{above} is not in {path}");
            Assert.Equal(lines[at][..(lines[at].Length - lines[at].TrimStart().Length)] + line, lines[at + 1]);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_row_button_goes_under_the_lists_command_with_the_rows_record_and_is_taken_out_as_written(string engine)
        {
            var host = await hosts.For(engine);
            var lists = await CodedDesigns.KindListsAsync(host);
            var admin = await host.Admin();
            var process = await ProcessDesign.CreateAsync(admin, "Kinds page");
            var file = await ListAsync(host, admin, process, "kindRows");
            var before = File.ReadAllText(file);
            var card = typeof(KindCardProcess).FullName;

            // What a button may start: Kind card, with its fields; the list's rows are AbsenceKind records.
            var choices = (await admin.Api.Get<ButtonChoicesDto>($"api/PageDesign/{process.Id}/Buttons?command=kindRows")).Ok();
            Assert.Equal(nameof(AbsenceKind), choices.Table);
            Assert.Equal(["Kind", "Name", "Days"], Assert.Single(choices.Processes, p => p.Id == lists.Card.Id).Fields.Select(f => f.Code));
            Assert.DoesNotContain(choices.Processes, p => p.Id == process.Id); // no code runs for it yet

            // Edit: Kind gets the row's record - the command marked read-only, its rows given the record (shown by Name).
            var page = (await AddRowAsync(admin, process, "kindRows", new AddButtonRequest(lists.Card.Id, "Edit", [new ButtonFillRequest("Kind", null, true)]))).Ok();
            var command = "[Command(\"kindRows\", ReadOnly = true)] // the name the page calls it by: <bpm-list command=\"kindRows\">";
            var edit = $"[RowAction(typeof({card}), \"Edit\", Fill = \"Kind=AbsenceKind\")]";
            Under(file, command, edit);
            Assert.Contains(".Select(r => new { r.Id, r.Name, r.Days, AbsenceKind = new Reference(r.Id, r.Name) })", Lines(file));
            var button = Assert.Single(page.Buttons);
            Assert.Equal(("kindRows", "Edit", lists.Card.Name, file), (button.Command, button.Label, button.Process, button.Path));
            Assert.Equal(edit, Lines(file)[button.Line - 1]);

            // Copy: a column of the row into a field; the record is there already, nothing else changes.
            (await AddRowAsync(admin, process, "kindRows", new AddButtonRequest(lists.Card.Id, "Copy", [new ButtonFillRequest("Name", "Name")]))).Ok();
            Under(file, edit, $"[RowAction(typeof({card}), \"Copy\", Fill = \"Name=Name\")]");
            Assert.Single(Lines(file), l => l.Contains("new Reference(", StringComparison.Ordinal));

            // Refused, nothing written.
            var written = File.ReadAllText(file);
            Assert.Equal(["There is a button \"Edit\" here already."],
                (await AddRowAsync(admin, process, "kindRows", new AddButtonRequest(lists.Card.Id, "Edit", []))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(["The process started has no field \"Nope\" a button fills."],
                (await AddRowAsync(admin, process, "kindRows", new AddButtonRequest(lists.Card.Id, "Open", [new ButtonFillRequest("Nope", "Name")]))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(["Name is not a Dropdown: the row's record goes into a Dropdown."],
                (await AddRowAsync(admin, process, "kindRows", new AddButtonRequest(lists.Card.Id, "Open", [new ButtonFillRequest("Name", null, true)]))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(["Choose a process you may design whose code runs."],
                (await AddRowAsync(admin, process, "kindRows", new AddButtonRequest(process.Id, "Open", []))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(["This process's code has no command \"nope\"."],
                (await AddRowAsync(admin, process, "nope", new AddButtonRequest(lists.Card.Id, "Open", []))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(written, File.ReadAllText(file));

            // A query changed by hand: no record added (the line to add said) and not marked read-only - a button with a column still goes.
            var other = await ListAsync(host, admin, process, "kindRows2");
            File.WriteAllText(other, File.ReadAllText(other).Replace(".ToList();", ".Take(5).ToList();"));
            var changed = File.ReadAllText(other);
            Assert.Contains("give each row AbsenceKind = new Reference(r.Id, r.Name) (r: the query's row) yourself",
                Assert.Single((await AddRowAsync(admin, process, "kindRows2", new AddButtonRequest(lists.Card.Id, "Edit", [new ButtonFillRequest("Kind", null, true)])))
                    .Refused(HttpStatusCode.BadRequest)), StringComparison.Ordinal);
            Assert.Equal(changed, File.ReadAllText(other));
            (await AddRowAsync(admin, process, "kindRows2", new AddButtonRequest(lists.Card.Id, "Copy", [new ButtonFillRequest("Name", "Name")]))).Ok();
            Under(other, "[Command(\"kindRows2\")] // the name the page calls it by: <bpm-list command=\"kindRows2\">", $"[RowAction(typeof({card}), \"Copy\", Fill = \"Name=Name\")]");

            // A button line changed by hand is not taken out.
            File.WriteAllText(other, File.ReadAllText(other).Replace("Fill = \"Name=Name\")]", "Fill = \"Name=Name\", When = \"IsDeleted\")]"));
            changed = File.ReadAllText(other);
            Assert.StartsWith("The button \"Copy\" (", Assert.Single((await RemoveAsync(admin, process, "kindRows2", "Copy")).Refused(HttpStatusCode.BadRequest)), StringComparison.Ordinal);
            Assert.Equal(changed, File.ReadAllText(other));

            // Taken out as written: the file as it was, but read-only and with the rows' record.
            (await RemoveAsync(admin, process, "kindRows", "Copy")).Ok();
            Assert.Empty((await RemoveAsync(admin, process, "kindRows", "Edit")).Ok().Buttons.Where(b => b.Command == "kindRows"));
            Assert.Equal(before.Replace("[Command(\"kindRows\")]", "[Command(\"kindRows\", ReadOnly = true)]").Replace("r.Days })", "r.Days, AbsenceKind = new Reference(r.Id, r.Name) })"),
                File.ReadAllText(file));
            var errors = CompileErrors(Path.GetDirectoryName(Path.GetDirectoryName(file))!);
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_start_button_goes_under_the_process_class_filled_from_this_pages_fields_and_is_taken_out_as_written(string engine)
        {
            var host = await hosts.For(engine);
            var lists = await CodedDesigns.KindListsAsync(host);
            var admin = await host.Admin();
            var process = await ProcessDesign.CreateAsync(admin, "Kinds start");
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest("Title", FieldDataTypes.Text))).Ok();
            var file = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[Process(\"{process.Id}\")]", StringComparison.OrdinalIgnoreCase));
            var before = File.ReadAllText(file);
            var card = typeof(KindCardProcess).FullName;
            Assert.Null((await admin.Api.Get<ButtonChoicesDto>($"api/PageDesign/{process.Id}/Buttons")).Ok().Table);

            var page = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/StartButtons", new AddButtonRequest(lists.Card.Id, "New kind card", []))).Ok();
            var plain = $"[StartButton(typeof({card}), \"New kind card\")]";
            Under(file, $"[Process(\"{process.Id}\")]", plain);
            var button = Assert.Single(page.Buttons);
            Assert.Equal(((string?)null, "New kind card", lists.Card.Name), (button.Command, button.Label, button.Process));
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/StartButtons",
                new AddButtonRequest(lists.Card.Id, "New named card", [new ButtonFillRequest("Name", "Title")]))).Ok();
            Under(file, plain, $"[StartButton(typeof({card}), \"New named card\", Fill = \"Name=Title\")]");
            var errors = CompileErrors(Path.GetDirectoryName(file)!);
            Assert.True(errors.Count == 0, string.Join("\n", errors));

            // Filled only from this page's fields.
            Assert.Equal(["Choose the field of this page that fills Name."],
                (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/StartButtons", new AddButtonRequest(lists.Card.Id, "New card", [new ButtonFillRequest("Name", "Nope")])))
                    .Refused(HttpStatusCode.BadRequest));

            (await RemoveAsync(admin, process, null, "New named card")).Ok();
            Assert.Empty((await RemoveAsync(admin, process, null, "New kind card")).Ok().Buttons);
            Assert.Equal(before, File.ReadAllText(file));
        }

        // The errors of compiling a process's folder as a development machine's API compiles process code: on App.Sdk and the tests' own
        // code (the shared table, the started process), with the process project's usings.
        private static List<string> CompileErrors(string folder)
        {
            var trees = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq;"));
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(App.Sdk.StepResult).Assembly.Location)
                .Append(typeof(AbsenceKind).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Written", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        }
    }
}
