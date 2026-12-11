using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Net;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// "Add New / Edit / Delete…" on a list (2026-12-06; docs/processes/commands-and-lists.md): the designer makes a process for the
    /// list's records through its own steps - Start with "Save", a Dropdown of the table that opens the record, a field per column (not
    /// the Id or the times the store keeps), IsDeleted as "Removed from use", each written to the record chosen on Start - and puts
    /// "Edit" on the list's rows (the Dropdown gets the row's record) and "New …" on the page; all of it compiles. A table the product
    /// keeps is refused in a sentence, nothing made. On a host whose designers write code (CodeWritingHosts).
    /// </summary>
    public sealed class RecordProcessTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_lists_records_get_a_process_that_adds_changes_and_removes_them_from_use(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var page = await ProcessDesign.CreateAsync(admin, "Kinds kept");
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{page.Id}/Lists",
                new AddListRequest(nameof(AbsenceKind), "kindRows", ["Name", "Days"], null, false, null, null))).Ok();
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{page.Id}/Lists",
                new AddListRequest("User", "people", ["FirstName"], null, false, null, null))).Ok();

            // A product table is not changed by a process: refused, nothing made.
            Assert.Equal(["User is the product's table: its records are not changed by a process."],
                (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{page.Id}/Lists/people/RecordProcess", new RecordProcessRequest(null))).Refused(HttpStatusCode.BadRequest));

            var made = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{page.Id}/Lists/kindRows/RecordProcess", new RecordProcessRequest("Kind record"))).Ok();

            var folder = host.ProcessCodeFolder!;
            string Text(string name) => File.ReadAllText(Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).Single());
            // The process's fields: the Dropdown and one per column, IsDeleted as "Removed from use"; each written on Start to the
            // record chosen in the Dropdown.
            var post = Text("OnStartExit.cs");
            Assert.Contains("AbsenceKindRecord.Open(request.Context, request.Form.AbsenceKind)", post, StringComparison.Ordinal);
            var lines = post.Split('\n');
            foreach (var (column, field) in new[] { ("Name", "Name"), ("Days", "Days"), ("Note", "Note"), ("IsDeleted", "RemovedFromUse") })
                Assert.True(lines.Any(l => l.Contains($"absenceKind.{column} = ", StringComparison.Ordinal) && l.Contains($"request.Form.{field}", StringComparison.Ordinal)),
                    $"{column} is not written from {field}:\n{post}");
            Assert.DoesNotContain("CreatedAt", post, StringComparison.Ordinal);
            Assert.Contains("Open(IFlowContext context, Reference? chosen)", Text("AbsenceKindRecord.cs"), StringComparison.Ordinal);
            // The buttons: Edit on the list's rows, the row's record in the Dropdown; New on the page.
            Assert.Contains("[RowAction(typeof(App.Processes.KindRecord.KindRecordProcess), \"Edit\", Fill = \"AbsenceKind=AbsenceKind\")]", Text("KindRows.cs"), StringComparison.Ordinal);
            Assert.Contains("[StartButton(typeof(App.Processes.KindRecord.KindRecordProcess), \"New absence kind\")]", File.ReadAllText(
                Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Single(f => File.ReadAllText(f).Contains($"[Process(\"{page.Id}\")]", StringComparison.OrdinalIgnoreCase))),
                StringComparison.Ordinal);
            Assert.Equal(["Edit"], made.Buttons.Where(b => b.Command == "kindRows").Select(b => b.Label));
            var errors = CompileErrors(folder);
            Assert.True(errors.Count == 0, string.Join("\n", errors));

            // Asked again: the list has its Edit button already - refused before anything is made.
            Assert.Equal(["The list \"kindRows\" has a button \"Edit\" already."],
                (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{page.Id}/Lists/kindRows/RecordProcess", new RecordProcessRequest("Kind record 2"))).Refused(HttpStatusCode.BadRequest));
        }

        // The errors of compiling the process code as a development machine's API compiles it: on App.Sdk and the tests' own code.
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
