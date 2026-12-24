using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;
using App.Tests.Code.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Net;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// "Write to a table…" → the record chosen in a Dropdown (2026-12-05; docs/processes/writing-to-a-table.md "The record chosen in
    /// a Dropdown"): a field is written to the record a Dropdown of the form chooses - of one of the process's tables or of a shared
    /// table -, in the ticked steps' Post-work: Saves/&lt;Table&gt;Record.cs in its opened shape, the block opening the record and
    /// naming the record saved after; the Dropdown's choices, still as the designer wrote them, made to open any record with no
    /// read-only value; read back as written to that record. Refused in a sentence, nothing written: another kind of row of the
    /// same table, a second Dropdown on it, a Dropdown of another table, choices changed by hand, a shared table as this process's
    /// row. On a host whose designers write code (CodeWritingHosts).
    /// </summary>
    public sealed class OpenedRecordWriteTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        private static async Task<PageDesignFieldDto> AddFieldAsync(Person admin, ProcessDesign process, string label, string type) =>
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest(label, type))).Ok()
                .Fields.Single(f => f.Label == label);

        // A Dropdown made in the Dropdown dialog: its choices written by the designer (Fields/<Code>.cs), a record shown by one column.
        private static async Task<PageDesignFieldDto> DropdownAsync(Person admin, ProcessDesign process, string table, string label, string shownBy) =>
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Pickers", new AddPickerRequest(table, label, [shownBy], [], null))).Ok()
                .Fields.Single(f => f.Label == label);

        private static Task<Answer<PageDesignDto>> WriteAsync(Person admin, PageDesignFieldDto field, string table, string column, Guid step, Guid? openedBy) =>
            admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{field.Id}/Write", new WriteToRequest(table, column, null, false, false, [step], null, openedBy));

        private static string Written(ApiHost host, string name) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, name, SearchOption.AllDirectories).Single();

        private static string PostWork(ApiHost host, Guid step) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[StepExit(\"{step}\")]", StringComparison.OrdinalIgnoreCase));

        private static List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_field_is_written_to_the_record_chosen_in_a_dropdown_of_an_own_or_a_shared_table(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var start = process.Start.TemplateStepId;
            var pick = await DropdownAsync(admin, process, nameof(Verdict), "Verdict pick", nameof(Verdict.Note));
            Assert.Equal(nameof(Verdict), pick.PicksFrom);
            var choices = Written(host, "VerdictPick.cs");
            Assert.Contains("[FieldDefault(", File.ReadAllText(choices), StringComparison.Ordinal);
            var note = await AddFieldAsync(admin, process, "Verdict note", FieldDataTypes.Text);

            var page = (await WriteAsync(admin, note, nameof(Verdict), nameof(Verdict.Note), start, pick.Id)).Ok();

            // Read back: written to Verdict.Note of the record chosen in "Verdict pick", on Start.
            var written = Assert.Single(page.Fields.Single(f => f.Id == note.Id).WritesTo);
            Assert.Equal((nameof(Verdict), nameof(Verdict.Note), pick.Id), (written.Table, written.Column, written.OpenedBy));
            Assert.Equal([start], written.Steps);
            // The record file, opened shape: Open takes the Dropdown's value; the required columns no field writes are reminded.
            var record = Written(host, "VerdictRecord.cs");
            var recordLines = Lines(record);
            Assert.Contains("public static Verdict Open(IFlowContext context, Reference? chosen) =>", recordLines);
            Assert.Contains(DataCode.RecordReminder(nameof(Verdict.DecidedById)), recordLines);
            Assert.Contains("if (verdict.DecidedAt == default) return NotSaved(\"Decided at must be filled.\");", recordLines);
            // Start's Post-work: the record chosen opened, the field's line, the record saved and named.
            var post = PostWork(host, start);
            var postLines = Lines(post);
            Assert.Contains("var verdict = VerdictRecord.Open(request.Context, request.Form.VerdictPick);", postLines);
            Assert.Contains("verdict.Note = request.Form.VerdictNote;", postLines);
            Assert.Contains("request.Form.VerdictPick = new Reference(verdict.Id, verdict.Note); // the Dropdown names the record saved (a new one too)", postLines);
            // The Dropdown's choices, still as the designer wrote them: now every record, and no read-only value.
            var opened = File.ReadAllText(choices);
            Assert.DoesNotContain("[FieldDefault(", opened, StringComparison.Ordinal);
            Assert.Contains("searched as the person types - the record the form changes.", opened, StringComparison.Ordinal);

            // A shared table: its record by the class's full name.
            var notePick = await DropdownAsync(admin, process, nameof(SharedNote), "Note pick", nameof(SharedNote.Text));
            var line = await AddFieldAsync(admin, process, "Note line", FieldDataTypes.Text);

            page = (await WriteAsync(admin, line, nameof(SharedNote), nameof(SharedNote.Text), start, notePick.Id)).Ok();

            Assert.Equal(notePick.Id, Assert.Single(page.Fields.Single(f => f.Id == line.Id).WritesTo).OpenedBy);
            var sharedRecord = Written(host, "SharedNoteRecord.cs");
            Assert.Contains("public static global::App.Tests.Code.Shared.SharedNote Open(IFlowContext context, Reference? chosen) =>", Lines(sharedRecord));
            postLines = Lines(post);
            Assert.Contains("var sharedNote = SharedNoteRecord.Open(request.Context, request.Form.NotePick);", postLines);
            Assert.Contains("sharedNote.Text = request.Form.NoteLine ?? sharedNote.Text;", postLines);
            var noteChoices = Written(host, "NotePick.cs");
            Assert.DoesNotContain("[FieldDefault(", File.ReadAllText(noteChoices), StringComparison.Ordinal);

            // What the designer wrote compiles together, with the process's own class and form (and the record files Start's Post-work
            // names - the other test of this class may have given it a block of its own).
            var records = Directory.EnumerateFiles(Path.GetDirectoryName(record)!, "*Record.cs").ToArray();
            var errors = CompileErrors(host, [.. records, post, choices, noteChoices]);
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Another_kind_of_row_a_second_dropdown_another_tables_dropdown_and_hand_changed_choices_are_refused(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var start = process.Start.TemplateStepId;
            var pick = await DropdownAsync(admin, process, nameof(Remark), "Remark pick", nameof(Remark.Text));
            (await WriteAsync(admin, await AddFieldAsync(admin, process, "Remark text", FieldDataTypes.Text), nameof(Remark), nameof(Remark.Text), start, pick.Id)).Ok();
            var record = Path.GetRelativePath(host.ProcessCodeFolder!, Written(host, "RemarkRecord.cs")).Replace('\\', '/');

            // This process's row into a table that takes the record chosen in a Dropdown.
            var other = await AddFieldAsync(admin, process, "Remark text 2", FieldDataTypes.Text);
            Assert.Equal([$"Remark takes the record chosen in a Dropdown ({record}): this process's own row goes into a table of its own."],
                (await WriteAsync(admin, other, nameof(Remark), nameof(Remark.Text), start, null)).Refused(HttpStatusCode.BadRequest));
            // A second Dropdown on the same table.
            var second = await DropdownAsync(admin, process, nameof(Remark), "Remark pick 2", nameof(Remark.Text));
            Assert.StartsWith("Remark takes the record chosen in \"Remark pick\" already (",
                Assert.Single((await WriteAsync(admin, other, nameof(Remark), nameof(Remark.Text), start, second.Id)).Refused(HttpStatusCode.BadRequest)), StringComparison.Ordinal);
            // A Dropdown of another table.
            var part = await DropdownAsync(admin, process, nameof(DecisionPart), "Part pick", nameof(DecisionPart.Note));
            Assert.Equal(["\"Part pick\" does not pick from Remark: the record written is the one chosen in a Dropdown of Remark."],
                (await WriteAsync(admin, other, nameof(Remark), nameof(Remark.Text), start, part.Id)).Refused(HttpStatusCode.BadRequest));
            // Choices changed by hand that still give a read-only value: named, nothing written.
            var partChoices = Written(host, "PartPick.cs");
            File.AppendAllText(partChoices, "// the developer's line\n");
            var changed = File.ReadAllText(partChoices);
            var partNote = await AddFieldAsync(admin, process, "Part note", FieldDataTypes.Text);
            Assert.Contains("gives \"Part pick\" its first record where it is read-only - take that method out",
                Assert.Single((await WriteAsync(admin, partNote, nameof(DecisionPart), nameof(DecisionPart.Note), start, part.Id)).Refused(HttpStatusCode.BadRequest)),
                StringComparison.Ordinal);
            Assert.Equal(changed, File.ReadAllText(partChoices));
            Assert.Empty(Directory.EnumerateFiles(host.ProcessCodeFolder!, "DecisionPartRecord.cs", SearchOption.AllDirectories));
            // A shared table takes no "this process's row".
            Assert.Equal(["Choose one of this process's tables to write to (a new table works as soon as its code compiles)."],
                (await WriteAsync(admin, other, nameof(SharedNote), nameof(SharedNote.Text), start, null)).Refused(HttpStatusCode.BadRequest));
        }

        // The errors of compiling these files with the process folder's process class and form class (the Decisions design's, which
        // the designer wrote), on App.Sdk and the tests' own models, as a development machine's API compiles process code.
        private static List<string> CompileErrors(ApiHost host, params string[] files)
        {
            var own = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f) is var text && (text.Contains($"[Process(\"{DecisionsProcess.Id}\")]", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("// bpm:form-fields begin", StringComparison.Ordinal)));
            var trees = own.Concat(files)
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq; "
                    + $"global using {typeof(Verdict).Namespace};"));
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(App.Sdk.StepResult).Assembly.Location)
                .Append(typeof(Verdict).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Written", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        }
    }
}
