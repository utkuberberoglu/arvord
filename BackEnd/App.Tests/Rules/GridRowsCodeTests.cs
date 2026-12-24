using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Domain.Entities;
using CleanApp.API.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace App.Tests.Rules
{
    /// <summary>
    /// What the page designer writes for a grid's rows written to a table (SDK 1.18; docs/processes/writing-to-a-table.md "A grid's
    /// rows"): the grid's row class gets [RowId] and keeps it; Saves/&lt;Table&gt;Rows.cs, written once, opens a grid row's table
    /// row by its Id (this process's rows read once per press), saves it - a new one only with its required columns, the sentence
    /// naming the grid and the row - and takes out the rows whose grid row is gone (deleted, or marked when the table has
    /// IsDeleted); each ticked step's Post-work has the grid's loop, the next column above its marker, a column's line taken out as
    /// written and the loop with its last line; what cannot be changed safely is refused with the lines to add by hand; an
    /// action's ready code sets something on every row and leaves the saving to the Post-work. Everything compiles together.
    /// </summary>
    public sealed class GridRowsCodeTests
    {
        private static readonly Guid Step = Guid.Parse("4d5e6f7a-8b9c-4d0e-9f1a-2b3c4d5e6f7a");
        private static readonly Guid Members = Guid.Parse("5e6f7a8b-9c0d-4e1f-8a2b-3c4d5e6f7a8b");
        private static readonly ProcessClassNames Names = new("App.Processes.Crews", "CrewsProcess", "CrewsFormData", "CrewMemberRows");

        private static DataModelInfo Model<T>()
        {
            var problems = new List<string>();
            var models = DataModels.Find(typeof(GridRows.GridRowsProcess), problems);
            Assert.Empty(problems);
            return models.Single(m => m.Type == typeof(T));
        }

        private static TemplateWorkflowField Field(Guid id, string code, string type, int order, Guid? grid = null) =>
            new() { Id = id, Code = code, Label = code, Datatype = type, Sortorder = order, Parentfieldid = grid };

        private static readonly TemplateWorkflowField[] Fields =
        [
            Field(Members, "Members", FieldDataTypes.Table, 0),
            Field(Guid.Parse("6f7a8b9c-0d1e-4f2a-9b3c-4d5e6f7a8b9c"), "Name", FieldDataTypes.Text, 0, Members),
            Field(Guid.Parse("7a8b9c0d-1e2f-4a3b-8c4d-5e6f7a8b9c0d"), "Days", FieldDataTypes.Number, 1, Members)
        ];

        // A step's Post-work as the Flow designer writes it, its body's lines given.
        private static string PostWork(string body) => string.Join("\n",
        [
            "using App.Sdk;",
            "",
            $"namespace {Names.Namespace}",
            "{",
            $"    public sealed partial class {Names.ClassName}",
            "    {",
            $"        [StepExit(\"{Step}\")] // the step's Id: \"Start\"",
            $"        public StepResult OnStartExit(StepRequest<{Names.FormName}> request)",
            "        {",
            .. body.Split('\n').Select(l => l.Length == 0 ? l : "            " + l),
            "        }",
            "    }",
            "}",
            ""
        ]);

        private static readonly string Skeleton = PostWork("// request.Form holds the fields; what you set on it is saved.\nreturn StepResult.Continue();");

        private static Func<string, string, IReadOnlyList<string>> Cells(params string[] columns) =>
            (row, gridRow) => columns.Select(c => DataCode.RowsLine(c, c == "Days" ? FieldDataTypes.Number : FieldDataTypes.Text,
                typeof(GridRows.CrewMember).GetProperty(c)!, row, gridRow)).ToList();

        [Fact]
        public void The_post_work_gets_the_grids_loop_and_the_next_column_above_its_marker_and_both_read_back()
        {
            var (first, error) = StepCode.AddRows(Skeleton, Step, "CrewMember", "Members", "Members", Cells("Name"));
            Assert.Null(error);
            var (text, _) = StepCode.AddRows(first!, Step, "CrewMember", "Members", "Members", Cells("Days"));

            Assert.Equal(PostWork(string.Join("\n",
            [
                "// request.Form holds the fields; what you set on it is saved.",
                "",
                "// Saves each row of \"Members\" to the CrewMember table and takes out the rows taken out of it (Saves/CrewMemberRows.cs).",
                "var number = 0;",
                "foreach (var row in request.Form.Members ?? [])",
                "{",
                "    number++;",
                "    var crewMember = CrewMemberRows.Open(request.Context, row.RowId);",
                "    crewMember.Name = row.Name ?? crewMember.Name;",
                "    crewMember.Days = (int?)row.Days ?? crewMember.Days;",
                "    // bpm:fields CrewMember",
                "    if (CrewMemberRows.Save(request.Context, crewMember, number) is StepResult notSaved) return notSaved;",
                "}",
                "CrewMemberRows.RemoveGone(request.Context, request.Form.Members?.Select(row => row.RowId));",
                "return StepResult.Continue();"
            ])), text);

            // Read back: the grid on the table's Id (its open line), each column as "<Grid>.<Column>".
            var writes = StepCode.Writes(text!);
            Assert.Equal(new[] { ("Id", "Members"), ("Name", "Members.Name"), ("Days", "Members.Days") }, writes.Select(w => (w.Column, w.Field)));
            Assert.All(writes, w => Assert.Equal((Step, "CrewMember"), (w.StepId, w.Table)));
            Assert.True(StepCode.SavesRow(text!, Step, "CrewMember"));

            // A column's line goes as written; the loop goes whole - the empty line above it too - with its last line, or with its grid.
            var oneLess = StepCode.Remove(text!, Step, "CrewMember", "Members.Days", null)!;
            Assert.Equal(first, oneLess);
            Assert.Equal(Skeleton, StepCode.Remove(oneLess, Step, "CrewMember", "Members.Name", null));
            Assert.Equal(Skeleton, StepCode.Remove(text!, Step, "CrewMember", "Members", null));
            // Kept for an action that opens the rows (keepBlock): the loop stays without a column.
            Assert.Contains("CrewMemberRows.Open(", StepCode.Remove(oneLess, Step, "CrewMember", "Members.Name", null, keepBlock: true)!, StringComparison.Ordinal);
            // A line changed by hand stays, and so does its loop.
            var changed = text!.Replace("crewMember.Days = (int?)row.Days ?? crewMember.Days;", "crewMember.Days = (int?)row.Days ?? 1;", StringComparison.Ordinal);
            var left = StepCode.Remove(changed, Step, "CrewMember", "Members.Name", null)!;
            Assert.Contains("crewMember.Days = (int?)row.Days ?? 1;", left, StringComparison.Ordinal);
            Assert.Contains("foreach (var row in request.Form.Members ?? [])", left, StringComparison.Ordinal);
        }

        [Fact]
        public void A_post_work_that_returns_early_is_refused_with_the_loop_to_add_by_hand_and_names_are_kept_free()
        {
            var early = PostWork("if (request.IsRevisit) return StepResult.Continue();\nreturn StepResult.Continue();");
            var (refused, error) = StepCode.AddRows(early, Step, "CrewMember", "Members", "Members", Cells("Name"));
            Assert.Null(refused);
            Assert.Contains("returns before its end", error, StringComparison.Ordinal);
            Assert.Contains("foreach (var row in request.Form.Members ?? [])", error, StringComparison.Ordinal);
            Assert.Contains("crewMember.Name = row.Name ?? crewMember.Name;", error, StringComparison.Ordinal);

            // The method's own names are never taken: the loop's are the next free ones.
            var busy = PostWork("var row = 1;\nvar number = 2;\nvar crewMember = 3;\nreturn StepResult.Continue();");
            var (text, _) = StepCode.AddRows(busy, Step, "CrewMember", "Members", "Members", Cells("Name"));
            Assert.Contains("var number2 = 0;", text, StringComparison.Ordinal);
            Assert.Contains("foreach (var row2 in request.Form.Members ?? [])", text, StringComparison.Ordinal);
            Assert.Contains("crewMember2.Name = row2.Name ?? crewMember2.Name;", text, StringComparison.Ordinal);
            Assert.Equal(new[] { ("Name", "Members.Name") }, StepCode.Writes(text!).Skip(1).Select(w => (w.Column, w.Field)));
        }

        [Fact]
        public void The_rows_file_the_form_the_loop_and_an_actions_ready_code_compile_together()
        {
            var crew = Model<GridRows.CrewMember>();
            var instance = DataCode.InstanceReference(crew)!;
            var rows = DataCode.Rows(Names, crew, instance, "Members", "Members", ["Name"]);

            Assert.Contains("public static CrewMember Open(IFlowContext context, Guid rowId)", rows, StringComparison.Ordinal);
            Assert.Contains("rows[rowId] = crewMember = new CrewMember { Id = rowId, ProcessId = context.InstanceId };", rows, StringComparison.Ordinal);
            Assert.Contains("public static StepResult? Save(IFlowContext context, CrewMember crewMember, int number)", rows, StringComparison.Ordinal);
            Assert.Contains("if (string.IsNullOrEmpty(crewMember.Name)) return NotSaved(number, \"Name must be filled.\");", rows, StringComparison.Ordinal);
            // Days: required, no column of the grid written to it yet - a reminder above its check.
            Assert.Contains(DataCode.RowsReminder("Days"), rows, StringComparison.Ordinal);
            Assert.Contains("context.Data.Set<CrewMember>().Remove(gone.Id); // deleted from the table", rows, StringComparison.Ordinal);
            Assert.Contains(".Where(r => r.ProcessId == context.InstanceId)", rows, StringComparison.Ordinal);
            Assert.Contains("StepResult.Reject($\"Members, row {number}: {sentence}\")", rows, StringComparison.Ordinal);
            Assert.Equal("CrewMember", DataCode.RowsTableOf("CrewMemberRows", rows.Split('\n')));
            Assert.Equal("Members", DataCode.RowsGridOf(rows.Split('\n')));
            // A table with a yes/no IsDeleted: a row taken out of the grid is marked, not deleted.
            var note = Model<GridRows.CrewNote>();
            var marked = DataCode.Rows(Names with { FileName = "CrewNoteRows" }, note, DataCode.InstanceReference(note)!, "Notes", "Notes", []);
            Assert.Contains("gone.IsDeleted = true; // kept in the table, marked deleted", marked, StringComparison.Ordinal);

            // A required column written later gets its check, in the rows file's shape.
            var withoutDays = string.Join("\n", rows.Split('\n').Where(l => !l.Contains("crewMember.Days == default", StringComparison.Ordinal)));
            var (checkedText, checkError) = RecordCode.AddRowsCheck(withoutDays, "CrewMember", "Days",
                (row, number) => DataCode.RequiredCheck("Days", typeof(int), row, number: number)!);
            Assert.Null(checkError);
            Assert.Contains("if (crewMember.Days == default) return NotSaved(number, \"Days must be filled.\");", checkedText, StringComparison.Ordinal);

            // The grid's row class gets [RowId], and keeps it when the block is written again.
            var members = FormCode.Members(Fields, new HashSet<string> { "Members" });
            Assert.Contains(string.Join("\n", FormCode.RowIdMember.Select(l => "    " + l)), members, StringComparison.Ordinal);
            var form = FormCode.Write(FormCode.NewFile(Names.Namespace, Names.FormName, "Crews"), Names.FormName, members).Text!;
            Assert.Equal(new[] { "Members" }, FormCode.RowIdGrids(form, Names.FormName));
            Assert.DoesNotContain("[RowId]", FormCode.Members(Fields), StringComparison.Ordinal);

            var (postWork, _) = StepCode.AddRows(Skeleton, Step, "CrewMember", "Members", "Members", Cells("Name", "Days"));
            var action = FlowCode.Action(Names with { FileName = "OnCheckApprove" }, Guid.NewGuid(), "Check", "Approve",
                new FlowCode.ActionRow("CrewMember", false, "IsApproved", "Steps/OnCheckExit.cs", "Members"));
            Assert.Contains(string.Join("\n",
            [
                "            foreach (var row in request.Form.Members ?? [])",
                "            {",
                "                var crewMember = CrewMemberRows.Open(request.Context, row.RowId);",
                "                // e.g. crewMember.IsApproved = true;",
                "            }"
            ]), action.ReplaceLineEndings("\n"), StringComparison.Ordinal);
            Assert.Contains(DataCode.PostWorkSavesRows("CrewMember", "Steps/OnCheckExit.cs"), action, StringComparison.Ordinal);
            Assert.DoesNotContain("CrewMemberRows.Save", action, StringComparison.Ordinal);

            var process = $"using App.Sdk;\nnamespace {Names.Namespace}\n{{\n    [Process(\"{Guid.NewGuid()}\")]\n"
                + $"    public sealed partial class {Names.ClassName} : ProcessDefinition<{Names.FormName}> {{ }}\n}}\n";
            var model = $$"""
                using App.Sdk;
                namespace {{Names.Namespace}}
                {
                    [DataModel("{{Guid.NewGuid()}}")]
                    public sealed class CrewMember
                    {
                        public Guid Id { get; set; }
                        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid ProcessId { get; set; }
                        [MaxLength(100)] public string Name { get; set; } = "";
                        public int Days { get; set; }
                        public bool? IsApproved { get; set; }
                    }
                }
                """;
            Assert.Empty(CompileErrors(form, process, model, rows, postWork!, action));
        }

        // The errors of compiling these texts as process code is compiled: on App.Sdk, with the process project's usings.
        private static List<string> CompileErrors(params string[] texts)
        {
            var trees = texts.Select(t => CSharpSyntaxTree.ParseText(t))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq;"));
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(App.Sdk.StepResult).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Written", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        }
    }
}

// The models the generated rows file is checked on: an owner that is not a [Process], so the tests' API never loads them.

namespace App.Tests.Rules.GridRows
{
    using App.Sdk;

    public sealed class GridRowsProcess;

    /// <summary>A crew member: ProcessId says whose rows these are; Name and Days are required.</summary>
    [DataModel("8b9c0d1e-2f3a-4b4c-9d5e-6f7a8b9c0d1e")]
    public sealed class CrewMember
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid ProcessId { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        public int Days { get; set; }
        public bool? IsApproved { get; set; }
    }

    /// <summary>A note of a crew whose rows are kept when taken out of the grid: marked IsDeleted.</summary>
    [DataModel("9c0d1e2f-3a4b-4c5d-8e6f-7a8b9c0d1e2f")]
    public sealed class CrewNote
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid ProcessId { get; set; }
        [MaxLength(200)] public string? Text { get; set; }
        public bool IsDeleted { get; set; }
    }
}
