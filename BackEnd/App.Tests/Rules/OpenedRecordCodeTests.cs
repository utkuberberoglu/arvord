using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Sdk;
using App.Tests.Code.Shared;
using CleanApp.API.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace App.Tests.Rules
{
    /// <summary>
    /// What the page designer writes for the record chosen in a Dropdown (2026-12-05; docs/processes/writing-to-a-table.md "The
    /// record chosen in a Dropdown"): the record file's opened shape - Open takes the Dropdown's value, Save refuses a record that is
    /// not there -, the step's block that opens it and names the record saved after, read back and taken out as written; the
    /// Dropdown's choices that open a record (every record, the removed ones marked, no read-only value) read back from the Picker's
    /// shape; a shared table's and (2026-12-06) another process's table by the class's full name. The texts compile together.
    /// </summary>
    public sealed class OpenedRecordCodeTests
    {
        private static readonly Guid Step = Guid.Parse("da2f4ec0-5c1e-4044-8537-7cb5e7d1f4a2");
        private static readonly Guid KindField = Guid.Parse("b95b2251-bb4b-477f-89e9-ca3b1ebe22a9");
        private static readonly ProcessClassNames Names = new("App.Processes.KindEdit", "KindEditProcess", "KindEditFormData", "Kind");

        private static readonly string Skeleton = string.Join("\n",
            "using App.Sdk;",
            "",
            "namespace App.Processes.KindEdit",
            "{",
            "    public sealed partial class KindEditProcess",
            "    {",
            $"        [StepExit(\"{Step}\")] // the step's Id: \"Start\"",
            "        public StepResult OnStartExit(StepRequest<KindEditFormData> request)",
            "        {",
            "            return StepResult.Continue();",
            "        }",
            "    }",
            "}",
            "");

        private const string Form = """
            using App.Sdk;
            namespace App.Processes.KindEdit
            {
                [Process("75c627ca-6b25-4371-a8f3-84ecbb3a8e2d")]
                public sealed partial class KindEditProcess : ProcessDefinition<KindEditFormData> { }
                public sealed class KindEditFormData
                {
                    [Field("b95b2251-bb4b-477f-89e9-ca3b1ebe22a9")] public Reference? Kind { get; set; }
                    [Field("7d3d4cc3-e41b-4430-b195-a5cdbc1b5024")] public string? Name { get; set; }
                    [Field("9a6b651a-357a-4be8-bb5c-b46b7d71d709")] public bool? Removed { get; set; }
                }
            }
            """;

        // The tests' shared module's models (AbsenceKind: Name required, IsDeleted) and the table as the designer offers it.
        private static (DataModelInfo Model, DataTableInfo Table) AbsenceKindTable()
        {
            var problems = new List<string>();
            var models = DataModels.Find(typeof(SharedModule), problems);
            Assert.Empty(problems);
            var table = DataCatalog.For(null, [new CompiledModule { DataModels = models }]).Single(t => t.Name == nameof(AbsenceKind));
            return (models.Single(m => m.Type == typeof(AbsenceKind)), table);
        }

        private static List<string> Trimmed(string text) => text.Split('\n').Select(l => l.Trim()).ToList();

        [Fact]
        public void The_block_opens_the_record_chosen_names_the_record_saved_after_and_is_read_back_and_taken_out_as_written()
        {
            var opened = new OpenedBy("Kind", ["Name"]);
            var (text, error) = StepCode.Add(Skeleton, Step, nameof(AbsenceKind),
                row => [DataCode.PostWorkLine("Name", FieldDataTypes.Text, "Name", typeof(string), false, row)], opened: opened);

            Assert.Null(error);
            var lines = Trimmed(text!);
            var at = lines.IndexOf(DataCode.PostWorkComment(nameof(AbsenceKind)));
            Assert.Equal(
            [
                "// Saves this step's fields to the AbsenceKind table (Saves/AbsenceKindRecord.cs).",
                "var absenceKind = AbsenceKindRecord.Open(request.Context, request.Form.Kind);",
                "absenceKind.Name = request.Form.Name ?? absenceKind.Name;",
                "// bpm:fields AbsenceKind",
                "if (AbsenceKindRecord.Save(request.Context, absenceKind) is StepResult notSaved) return notSaved;",
                "request.Form.Kind = new Reference(absenceKind.Id, absenceKind.Name); // the Dropdown names the record saved (a new one too)",
                "return StepResult.Continue();"
            ], lines.Skip(at).Take(7));
            // Read back: the field on the column, the record chosen in Kind; the step saves the table.
            var write = Assert.Single(StepCode.Writes(text!));
            Assert.Equal((nameof(AbsenceKind), "Name", "Name", "Kind"), (write.Table, write.Column, write.Field, write.OpenedBy));
            Assert.True(StepCode.SavesRow(text!, Step, nameof(AbsenceKind)));

            // The next field goes above the marker; then both taken out, as written: the block goes whole - the line naming the record too.
            var (two, _) = StepCode.Add(text!, Step, nameof(AbsenceKind), row => [DataCode.PostWorkLine("Removed", FieldDataTypes.Bool, "IsDeleted", typeof(bool), false, row)], opened: opened);
            Assert.Contains("absenceKind.IsDeleted = request.Form.Removed ?? absenceKind.IsDeleted;", Trimmed(two!));
            var one = StepCode.Remove(two!, Step, nameof(AbsenceKind), "Removed", null)!;
            Assert.Equal(text, one);
            Assert.Equal(Skeleton, StepCode.Remove(one, Step, nameof(AbsenceKind), "Name", null));
        }

        [Fact]
        public void The_opened_record_and_the_dropdown_that_opens_it_compile_with_the_block_and_read_back_as_theirs()
        {
            var (model, table) = AbsenceKindTable();
            var record = DataCode.OpenedRecord(Names with { FileName = "AbsenceKindRecord" }, model, table.TypeName, ["Name"]);
            var lines = Trimmed(record);

            Assert.True(DataCode.IsOpenedRecord(lines));
            Assert.True(DataCode.IsPresentRecord(lines));
            Assert.Equal(nameof(AbsenceKind), DataCode.RecordTableOf("AbsenceKindRecord", lines));
            Assert.Contains("public static global::App.Tests.Code.Shared.AbsenceKind Open(IFlowContext context, Reference? chosen) =>", lines);
            Assert.Contains("return NotSaved(\"The absence kind chosen is not there any more: choose another one.\");", lines);
            Assert.Contains("if (string.IsNullOrEmpty(absenceKind.Name)) return NotSaved(\"Name must be filled.\");", lines);
            Assert.DoesNotContain(DataCode.RecordReminder("Name"), lines);
            Assert.False(DataCode.IsOpenedRecord(Trimmed(DataCode.Record(Names with { FileName = "AbsenceKindRecord" }, model, ["Name"]))));

            // The Dropdown that opens it: every record, those removed from use last and marked; no read-only value.
            var picker = DataCode.Picker(Names, table, KindField, "Kind", ["Name"], [("Days", "Days")]);
            var opens = DataCode.Picker(Names, table, KindField, "Kind", ["Name"], [("Days", "Days")], opens: true);
            Assert.Contains("[FieldDefault(", picker, StringComparison.Ordinal);
            Assert.DoesNotContain("[FieldDefault(", opens, StringComparison.Ordinal);
            Assert.DoesNotContain(".Where(r => !r.IsDeleted)", opens, StringComparison.Ordinal);
            Assert.Contains(".OrderBy(r => r.IsDeleted).ThenBy(r => r.Name)", opens, StringComparison.Ordinal);
            Assert.Contains("new Reference(r.Id, r.Name), r.Name, r.IsDeleted ? \"Removed from use\" : null)", opens, StringComparison.Ordinal);
            // What the designer reads back from the choices it wrote: what Picker was given, so it can tell they are as written.
            var parts = DataCode.PickerParts(picker, "Kind")!.Value;
            Assert.Equal((Names, "Kind"), (parts.Names, parts.Label));
            Assert.Equal(["Name"], parts.Shown);
            Assert.Equal([("Days", "Days")], parts.Fills);
            Assert.Equal(picker, DataCode.Picker(parts.Names, table, KindField, parts.Label, parts.Shown, parts.Fills));
            Assert.Equal("AbsenceKind", LookupCode.Tables(opens)[KindField]);

            // The record file, the step's block and the Dropdown's choices compile together.
            var (post, _) = StepCode.Add(Skeleton, Step, nameof(AbsenceKind),
                row => [DataCode.PostWorkLine("Name", FieldDataTypes.Text, "Name", typeof(string), false, row), DataCode.PostWorkLine("Removed", FieldDataTypes.Bool, "IsDeleted", typeof(bool), false, row)],
                opened: new OpenedBy("Kind", DataCode.ShownBy(opens)!));
            Assert.Empty(CompileErrors(Form, record, post!, DataCode.Picker(Names, table, KindField, "Kind", ["Name"], [], opens: true)));
        }

        [Fact]
        public void Another_processes_table_is_read_and_written_by_its_full_name_and_the_code_written_for_it_compiles()
        {
            // The tests' Leaves process's LeaveKind (its class lists its absences, another Leaves table), offered to a process as another
            // process's table (2026-12-06).
            var problems = new List<string>();
            var models = DataModels.Find(typeof(App.Tests.Code.Leaves.LeavesProcess), problems);
            Assert.Empty(problems);
            var table = DataCatalog.For(null, [], [("Leaves", models)]).Single(t => t.Name == nameof(App.Tests.Code.Leaves.LeaveKind));
            Assert.Equal(("Leaves", false, false), (table.Process, table.IsOwn, table.IsShared));
            Assert.Equal("global::App.Tests.Code.Leaves.LeaveKind", table.TypeName);
            var model = models.Single(m => m.Type == typeof(App.Tests.Code.Leaves.LeaveKind));

            var record = DataCode.OpenedRecord(Names with { FileName = "LeaveKindRecord" }, model, table.TypeName, ["Name"]);
            var choices = DataCode.Picker(Names, table, KindField, "Kind", ["Name"], [], opens: true);
            var (post, error) = StepCode.Add(Skeleton, Step, table.Name,
                row => [DataCode.PostWorkLine("Name", FieldDataTypes.Text, "Name", typeof(string), false, row)], opened: new OpenedBy("Kind", ["Name"]));

            Assert.Null(error);
            Assert.Contains("public static global::App.Tests.Code.Leaves.LeaveKind Open(IFlowContext context, Reference? chosen) =>", Trimmed(record));
            Assert.Contains("request.Context.Data.Query<global::App.Tests.Code.Leaves.LeaveKind>()", choices, StringComparison.Ordinal);
            Assert.Equal("LeaveKind", LookupCode.Tables(choices)[KindField]);
            Assert.Contains("var leaveKind = LeaveKindRecord.Open(request.Context, request.Form.Kind);", Trimmed(post!));
            Assert.Empty(CompileErrors(Form, record, post!, choices));
        }

        // The errors of compiling these texts as process code is compiled: on App.Sdk and the tests' own models, with the process
        // project's usings.
        private static List<string> CompileErrors(params string[] texts)
        {
            var trees = texts.Select(t => CSharpSyntaxTree.ParseText(t))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq;"));
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(Reference).Assembly.Location)
                .Append(typeof(AbsenceKind).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Written", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        }
    }
}
