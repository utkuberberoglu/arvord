using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// Another process's tables in the page designer (2026-12-06, owner's decision; docs/processes/data-tables.md "Using another
    /// process's table"): a process's sources offer them in their own group, named by their process; "Write to a table…" writes the
    /// record chosen in a Dropdown of one, its class by its full name, and the code compiles; the owner's Tables list says who uses
    /// the table, and the owner is not deleted while one does. The Share feature of 2026-12-05 is gone. On a host whose designers write
    /// code (CodeWritingHosts): the owner is the tests' Decisions process (its tables compiled from the tests' code), the user a new one.
    /// </summary>
    public sealed class OtherProcessTableDesignTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        private static List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();

        [Theory, ClassData(typeof(Engines))]
        public async Task Another_processes_table_is_offered_written_to_named_as_used_and_keeps_its_process_from_being_deleted(string engine)
        {
            var host = await hosts.For(engine);
            var owner = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var user = await ProcessDesign.CreateAsync(admin, "Verdict notes");
            var start = user.Start.TemplateStepId;

            // Offered in its own group: not this process's, not shared, named by its process.
            var page = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{user.Id}")).Ok();
            var verdict = Assert.Single(page.DataTables, t => t.Name == nameof(Verdict));
            Assert.Equal((owner.Name, false, false), (verdict.Process, verdict.IsOwn, verdict.IsShared));

            // A Dropdown of it, and a field written to the record chosen there on Start.
            page = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{user.Id}/Pickers", new AddPickerRequest(nameof(Verdict), "Verdict pick", [nameof(Verdict.Note)], [], null))).Ok();
            var pick = page.Fields.Single(f => f.Label == "Verdict pick");
            Assert.Equal(nameof(Verdict), pick.PicksFrom);
            var note = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{user.Id}/Fields", new SaveFieldRequest("Verdict note", FieldDataTypes.Text))).Ok()
                .Fields.Single(f => f.Label == "Verdict note");

            page = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{note.Id}/Write",
                new WriteToRequest(nameof(Verdict), nameof(Verdict.Note), null, false, false, [start], null, pick.Id))).Ok();

            var written = Assert.Single(page.Fields.Single(f => f.Id == note.Id).WritesTo);
            Assert.Equal((nameof(Verdict), nameof(Verdict.Note), pick.Id), (written.Table, written.Column, written.OpenedBy));
            var folder = Path.GetDirectoryName(Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[Process(\"{user.Id}\")]", StringComparison.OrdinalIgnoreCase)))!;
            Assert.Contains("public static global::App.Tests.Code.Decisions.Verdict Open(IFlowContext context, Reference? chosen) =>",
                Lines(Path.Combine(folder, "Saves", "VerdictRecord.cs")));
            Assert.Contains("var verdict = VerdictRecord.Open(request.Context, request.Form.VerdictPick);", Lines(Path.Combine(folder, "Steps", "OnStartExit.cs")));
            Assert.Contains("request.Context.Data.Query<global::App.Tests.Code.Decisions.Verdict>()", File.ReadAllText(Path.Combine(folder, "Fields", "VerdictPick.cs")),
                StringComparison.Ordinal);
            var errors = CompileErrors(Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories));
            Assert.True(errors.Count == 0, string.Join("\n", errors));

            // The owner's Tables list says who uses the table.
            var owned = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{owner.Id}")).Ok();
            Assert.Equal([user.Name], owned.ProcessTables.Single(t => t.Name == nameof(Verdict)).UsedBy);
            Assert.Empty(owned.ProcessTables.Single(t => t.Name == nameof(Remark)).UsedBy);

            // The owner is not deleted while it is used; nothing is.
            var refused = (await admin.Api.Delete<JsonElement>($"api/TemplateWorkflows/{owner.Id}")).Refused(HttpStatusCode.BadRequest);
            Assert.Equal([$"\"{owner.Name}\" is not deleted: other processes use its tables - Verdict by {user.Name}. Change their code first."], refused);
            Assert.Equal(HttpStatusCode.OK, (await admin.Api.Get<JsonElement>($"api/Design/Processes/{owner.Id}")).Status);

            // "Share this table…" of 2026-12-05 is gone.
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Api.Post<JsonElement>($"api/PageDesign/{owner.Id}/Tables/{nameof(Verdict)}/Share", new { })).Status);
        }

        // The errors of compiling the files written for the process (its class, form, choices, record, Post-work) as a development
        // machine's API compiles process code: on App.Sdk and the tests' own models, with the process project's usings.
        private static List<string> CompileErrors(IEnumerable<string> files)
        {
            var trees = files.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq;"));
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
