using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Sdk;
using CleanApp.API.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Logging.Abstractions;
using System.Reflection;

namespace App.Tests.Rules
{
    /// <summary>
    /// A process uses another process's tables (2026-12-06, owner's decision; docs/processes/data-tables.md "Using another process's
    /// table"): a model may point to another process's model - its navigation and key found as for its own -, but lists only its own;
    /// the designer offers another process's table only while its class name is no other table's there; who uses a process's tables
    /// is read from the code by the C# parser; and a process pointing to a model of a process whose code has problems is unavailable
    /// with a sentence naming it, while every process that runs reads and writes the other processes' models.
    /// </summary>
    public sealed class OtherProcessTableRuleTests
    {
        [Fact]
        public void A_model_points_to_another_processes_model_and_lists_only_its_own()
        {
            var others = DataModels.Find(typeof(Relations.ByModelName.ByModelNameProcess), []).Select(m => m.Type).ToList();
            var problems = new List<string>();

            var models = DataModels.Find(typeof(OtherTables.Notes.NotesProcess), problems, null, others);

            var note = models.Single(m => m.Type == typeof(OtherTables.Notes.Note));
            var reference = Assert.Single(note.References);
            Assert.Equal((nameof(OtherTables.Notes.Note.TypeId), typeof(Relations.ByModelName.LeaveTypes), "Type"),
                (reference.Property.Name, reference.Target, reference.Navigation?.Name));
            Assert.Equal(["Lister.Leaves: Leave is another process's or a shared module's table, and a list holds rows of this process's own tables - "
                + "read the Leave rows with request.Context.Data.Query<Leave>() instead."], problems);
            // Without the other processes' models, the navigation is no model's.
            var alone = new List<string>();
            DataModels.Find(typeof(OtherTables.Notes.NotesProcess), alone);
            Assert.Contains(alone, p => p.StartsWith("Note.Type: LeaveTypes cannot be stored", StringComparison.Ordinal));
        }

        [Fact]
        public void Another_processes_table_is_offered_only_while_its_name_is_no_other_tables_here()
        {
            var byName = DataModels.Find(typeof(Relations.ByName.ByNameProcess), []);
            var named = DataModels.Find(typeof(Relations.Named.NamedProcess), []);

            var tables = DataCatalog.For(null, [], [("Kinds", byName), ("People", named)]);

            // Kind and Leave are both processes' names: neither is offered; Person is one process's, named by it.
            Assert.DoesNotContain(tables, t => t.Name is "Kind" or "Leave");
            var person = Assert.Single(tables, t => t.Name == "Person");
            Assert.Equal(("People", "global::App.Tests.Rules.Relations.Named.Person"), (person.Process, person.TypeName));
            Assert.Equal("request.Context.Data.Query<global::App.Tests.Rules.Relations.Named.Person>()", person.Query);
        }

        [Fact]
        public void Who_uses_a_processes_tables_is_read_from_the_code_by_the_parser()
        {
            string[] classes = ["Kind", "Leave", "Absence"];
            const string qualified = """
                using App.Sdk;
                namespace App.Processes.Other
                {
                    public sealed partial class OtherProcess
                    {
                        // Absence in a comment; and a string: "App.Processes.Leaves.Absence"
                        public object M(IProcessData data) => (data.Query<global::App.Processes.Leaves.Kind>(), data.Query<Leaves.Leave>(), "App.Processes.Leaves.Absence");
                        public object N(OtherForm form) => form.Absence;
                    }
                }
                """;
            const string imported = """
                using App.Sdk;
                using App.Processes.Leaves;
                namespace App.Processes.Other
                {
                    public sealed class Uses
                    {
                        [References(typeof(Absence))] public Guid AbsenceId { get; set; }
                        public object M(IProcessData data) => data.Query<App.Processes.Others.Kind>();
                    }
                }
                """;

            Assert.Equal(["Kind", "Leave"], ModelUses.Named(qualified, "App.Processes.Leaves", classes).Order());
            Assert.Equal(["Absence"], ModelUses.Named(imported, "App.Processes.Leaves", classes));
            Assert.Empty(ModelUses.Named(qualified.Replace("App.Processes.Leaves.Kind", "App.Processes.Others.Kind").Replace("Leaves.Leave", "Others.Leave"),
                "App.Processes.Leaves", classes));
        }

        [Fact]
        public void A_process_pointing_to_a_broken_processes_model_waits_for_it_and_every_running_process_uses_the_others_models()
        {
            var fine = Catalog(brokenKinds: false);
            var cards = fine.Processes.Single(p => p.ClassName == "KindCardsProcess");
            var reader = fine.Processes.Single(p => p.ClassName == "ReaderProcess");
            Assert.All(fine.Processes, p => Assert.Empty(p.Problems));
            Assert.Equal(["Kind", "Leave", "Note"], reader.ProcessModels.Select(m => m.Type.Name).Order());
            Assert.Same(reader.ProcessModels, cards.ProcessModels);
            Assert.Equal("Kind", Assert.Single(cards.DataModels.Single().References).Target.Name);

            var broken = Catalog(brokenKinds: true);
            var kinds = broken.Processes.Single(p => p.ClassName == "KindsProcess");
            Assert.NotEmpty(kinds.Problems);
            // The process pointing to its model waits for it, saying why; one reading it only in code still runs, without its models.
            Assert.Equal([$"It uses Kind of the process KindsProcess, whose code has problems: {kinds.Problems[0]}"],
                broken.Processes.Single(p => p.ClassName == "KindCardsProcess").Problems);
            var stillRuns = broken.Processes.Single(p => p.ClassName == "ReaderProcess");
            Assert.Empty(stillRuns.Problems);
            Assert.Empty(stillRuns.ProcessModels);
        }

        // Three processes compiled in memory as process code is: Kinds (Kind, and Leave pointing to it - its list), KindCards (Note pointing
        // to Kinds' Kind) and Reader (no model). brokenKinds: a command of Kinds answers nothing - a problem of its code.
        private static ProcessCatalog Catalog(bool brokenKinds)
        {
            var code = $$"""
                using App.Sdk;
                namespace App.Processes.Kinds
                {
                    [Process("21b94d48-3df6-42af-a3bb-0d2f1cfdf71b")]
                    public sealed class KindsProcess : ProcessDefinition<KindsForm>
                    {
                        [Command("count")] public {{(brokenKinds ? "void" : "int")}} Count(CommandRequest<KindsForm> request) {{(brokenKinds ? "{ }" : "=> 0;")}}
                    }
                    public sealed class KindsForm { }
                    [DataModel("8bc763f2-3a00-49ea-bd8d-863b3ce21fee")]
                    public sealed class Kind
                    {
                        public Guid Id { get; set; }
                        public string Name { get; set; } = "";
                        public List<Leave> Leaves { get; set; } = [];
                    }
                    [DataModel("1bdf902c-2794-4f47-a88a-6cff0765c2b4")]
                    public sealed class Leave
                    {
                        public Guid Id { get; set; }
                        public Guid KindId { get; set; }
                        public Kind Kind { get; set; } = null!;
                    }
                }
                namespace App.Processes.KindCards
                {
                    [Process("4d38b69d-7d4d-4569-b866-cca090faab46")]
                    public sealed class KindCardsProcess : ProcessDefinition<KindCardsForm> { }
                    public sealed class KindCardsForm { }
                    [DataModel("62263b5e-1900-49e4-876d-c420bb090b81")]
                    public sealed class Note
                    {
                        public Guid Id { get; set; }
                        [References(typeof(App.Processes.Kinds.Kind))] public Guid KindId { get; set; }
                    }
                }
                namespace App.Processes.Reader
                {
                    [Process("0e0bd10d-8e50-418a-98c1-2d0671dcd4df")]
                    public sealed class ReaderProcess : ProcessDefinition<ReaderForm>
                    {
                        [Command("kinds", ReadOnly = true)]
                        public int Kinds(CommandRequest<ReaderForm> request) => request.Context.Data.Query<App.Processes.Kinds.Kind>().Count();
                    }
                    public sealed class ReaderForm { }
                }
                """;
            var trees = new[] { CSharpSyntaxTree.ParseText(code), CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq;") };
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(Reference).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("OtherTables" + Guid.NewGuid().ToString("N"), trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            using var image = new MemoryStream();
            var emitted = compilation.Emit(image);
            Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
            return new ProcessCatalog(new ProcessCodeAssembly(Assembly.Load(image.ToArray())), NullLogger<ProcessCatalog>.Instance);
        }
    }
}

// The models the rules are checked on (a class that is not a [Process] owns them, so the tests' API never loads them): another
// process's models pointed to (Relations.ByModelName, the owner's LeaveTypes shape) and listed.

namespace App.Tests.Rules.OtherTables.Notes
{
    using App.Sdk;

    public sealed class NotesProcess;

    [DataModel("05252ed0-bddc-4199-9233-eb79d8b6e9b5")]
    public sealed class Note
    {
        public Guid Id { get; set; }
        public Guid TypeId { get; set; }
        public Relations.ByModelName.LeaveTypes Type { get; set; } = null!;
    }

    [DataModel("af28e3b0-19e3-4cdd-9966-30ff0472fa5f")]
    public sealed class Lister
    {
        public Guid Id { get; set; }
        public List<Relations.ByModelName.Leave> Leaves { get; set; } = [];
    }
}
