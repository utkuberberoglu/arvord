using App.Application.Features.Designer;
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
    /// The buttons that start another process as the page designer writes them (2026-12-05; "Add a row button…" / "Add a start
    /// button…"): the attribute lines (DataCode.RowAction / StartButton), a row button under the designer's list command - which is
    /// marked ReadOnly and whose rows get the record (DataCode.RowRecord) - and a start button under the process class, each read back
    /// and taken out as written, the rest of the text as it was, in the file's line ends; a query changed by hand gets no record and is
    /// not marked; a button changed by hand is not taken out. The texts compile; NewErrors names only what a change brings.
    /// </summary>
    public sealed class ButtonCodeTests
    {
        private static readonly ProcessClassNames Names = new("App.Processes.KindsPage", "KindsPageProcess", "KindsPageFormData", "KindRows");
        private static readonly Guid ProcessId = Guid.Parse("4d1f0c3e-2b7a-4c55-9e61-0a8b7c6d5e4f");
        private static readonly string Target = typeof(App.Tests.Code.Kinds.KindEditProcess).FullName!;

        private static readonly string Process = string.Join("\n",
            "using App.Sdk;",
            "",
            "namespace App.Processes.KindsPage",
            "{",
            "    /// <summary>The code of the \"Kinds page\" process; the other files in this folder add to this class.</summary>",
            $"    [Process(\"{ProcessId}\")]",
            "    public sealed partial class KindsPageProcess : ProcessDefinition<KindsPageFormData>",
            "    {",
            "    }",
            "",
            "    public sealed class KindsPageFormData",
            "    {",
            "        [Field(\"0b6e4f2a-6c1d-4e8f-9a3b-5c7d9e1f2a4b\")] public string? Title { get; set; }",
            "    }",
            "}",
            "");

        // The designer's list of the tests' shared AbsenceKind table (Show as list).
        private static string List()
        {
            var problems = new List<string>();
            var table = DataCatalog.For(null, [new CompiledModule { DataModels = DataModels.Find(typeof(SharedModule), problems) }]).Single(t => t.Name == nameof(AbsenceKind));
            Assert.Empty(problems);
            return DataCode.List(Names, table, "kindRows", ["Name", "Days"], null, false, null, null);
        }

        [Fact]
        public void The_attribute_lines_are_the_designers()
        {
            Assert.Equal("[RowAction(typeof(KindCardProcess), \"Edit\", Fill = \"Kind=AbsenceKind;Name=Name\")]",
                DataCode.RowAction("KindCardProcess", "Edit", DataCode.Fill([("Kind", "AbsenceKind"), ("Name", "Name")])));
            Assert.Equal("[StartButton(typeof(App.Processes.Card.CardProcess), \"New \\\"card\\\" \\\\ kind\")]",
                DataCode.StartButton("App.Processes.Card.CardProcess", "New \"card\" \\ kind", DataCode.Fill([])));
            Assert.Equal("AbsenceKind = new Reference(r.Id, r.Code + \" \" + r.Name)", DataCode.RowRecord("AbsenceKind", ["Code", "Name"], "r"));
            Assert.Equal("AbsenceKind = new Reference(r.Id, r.Id.ToString())", DataCode.RowRecord("AbsenceKind", [], "r"));
        }

        [Theory]
        [InlineData("\n")]
        [InlineData("\r\n")]
        public void A_row_button_goes_under_the_designers_command_marks_it_read_only_gives_its_rows_the_record_and_goes_as_written(string newline)
        {
            var list = List().ReplaceLineEndings(newline);
            var attribute = DataCode.RowAction(Target, "Edit", "Kind=AbsenceKind");

            var (text, error) = ButtonCode.AddRowButton(list, "kindRows", attribute, row => DataCode.RowRecord("AbsenceKind", ["Name"], row), "KindRows.cs");

            Assert.Null(error);
            // Only these change: the command read-only, the button's line under it (its indentation, the file's line ends), the record.
            var marked = list.Replace("[Command(\"kindRows\")]", "[Command(\"kindRows\", ReadOnly = true)]")
                .Replace("r.Days })", "r.Days, AbsenceKind = new Reference(r.Id, r.Name) })");
            var command = "        [Command(\"kindRows\", ReadOnly = true)] // the name the page calls it by: <bpm-list command=\"kindRows\">" + newline;
            Assert.Equal(marked.Replace(command, command + "        " + attribute + newline), text);
            // Read back: the command, its table, the rows' record, the button at its line.
            var read = Assert.Single(ButtonCode.Commands(text!, "KindRows.cs", "KindRows.cs"));
            Assert.Equal(("kindRows", "App.Processes.KindsPage", "AbsenceKind", "AbsenceKind"), (read.Name, read.Namespace, read.Table, read.Record));
            var button = Assert.Single(read.Buttons);
            Assert.Equal(("Edit", Target), (button.Label, button.Target));
            Assert.Equal(attribute, text!.Split(newline)[button.Line - 1].Trim());
            Assert.Empty(CompileErrors(Process, text));

            // Taken out as written: the command stays read-only, its rows keep the record.
            var (removed, notRemoved) = ButtonCode.Remove(text, "kindRows", ProcessId, "Edit", "KindRows.cs");
            Assert.Null(notRemoved);
            Assert.Equal(marked, removed);
        }

        [Fact]
        public void A_query_changed_by_hand_gets_no_record_nor_read_only_and_a_button_changed_by_hand_stays()
        {
            var list = List().Replace(".ToList();", ".Take(5).ToList();");
            var attribute = DataCode.RowAction(Target, "Copy", "Name=Name");

            var (refused, why) = ButtonCode.AddRowButton(list, "kindRows", attribute, row => DataCode.RowRecord("AbsenceKind", ["Name"], row), "KindRows.cs");
            Assert.Null(refused);
            Assert.Contains("give each row AbsenceKind = new Reference(r.Id, r.Name) (r: the query's row) yourself", why, StringComparison.Ordinal);

            var (text, error) = ButtonCode.AddRowButton(list, "kindRows", attribute, null, "KindRows.cs");
            Assert.Null(error);
            Assert.Contains("[Command(\"kindRows\")] //", text, StringComparison.Ordinal);
            Assert.Null(Assert.Single(ButtonCode.Commands(text!, "KindRows.cs", "KindRows.cs")).Record);

            var hand = text!.Replace("Fill = \"Name=Name\")]", "Fill = \"Name=Name\", When = \"IsDeleted\")]");
            var (kept, notAsWritten) = ButtonCode.Remove(hand, "kindRows", ProcessId, "Copy", "KindRows.cs");
            Assert.Null(kept);
            Assert.Equal("The button \"Copy\" (KindRows.cs:13) is not as the designer writes it: take it out in the editor.", notAsWritten);
        }

        [Fact]
        public void A_start_button_goes_under_the_process_class_and_goes_as_written()
        {
            var first = DataCode.StartButton(Target, "New kind", "");
            var second = DataCode.StartButton(Target, "New titled kind", "Name=Title");

            var (one, error) = ButtonCode.AddStartButton(Process, ProcessId, first, "KindsPageProcess.cs");
            var (two, _) = ButtonCode.AddStartButton(one!, ProcessId, second, "KindsPageProcess.cs");

            Assert.Null(error);
            Assert.Equal(Process.Replace($"    [Process(\"{ProcessId}\")]\n", $"    [Process(\"{ProcessId}\")]\n    {first}\n    {second}\n"), two);
            var (space, buttons) = ButtonCode.StartButtons(two!, ProcessId, "KindsPageProcess.cs", "KindsPageProcess.cs")!.Value;
            Assert.Equal("App.Processes.KindsPage", space);
            Assert.Equal(["New kind", "New titled kind"], buttons.Select(b => b.Label));
            Assert.Empty(CompileErrors(two!));
            Assert.Equal(Process, ButtonCode.Remove(ButtonCode.Remove(two!, null, ProcessId, "New kind", "KindsPageProcess.cs").Text!, null, ProcessId, "New titled kind", "KindsPageProcess.cs").Text);
        }

        [Fact]
        public void New_errors_are_only_the_ones_a_change_brings()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "buttons-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                var process = Path.Combine(root, "KindsPageProcess.cs");
                // A file with an error of its own already: it stays the developer's, and a change that brings none passes.
                File.WriteAllText(process, Process.Replace("    {\n    }\n\n", "    {\n        private Missing? kept;\n    }\n\n"));
                string Shown(string path) => Path.GetFileName(path);
                var text = File.ReadAllText(process);

                Assert.Empty(ButtonCode.NewErrors([process], process, ButtonCode.AddStartButton(text, ProcessId, DataCode.StartButton("KindsPageProcess", "New kind", ""), "x").Text!, Shown));
                var broken = ButtonCode.NewErrors([process], process, ButtonCode.AddStartButton(text, ProcessId, DataCode.StartButton("App.Processes.Nowhere.NoProcess", "New", ""), "x").Text!, Shown);
                Assert.StartsWith("KindsPageProcess.cs(7): ", Assert.Single(broken), StringComparison.Ordinal);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        // The errors of compiling these texts as process code is compiled: on App.Sdk and the tests' own code (the shared table and the
        // started process), with the process project's usings.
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
