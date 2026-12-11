using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Tests.Code.Shared
{
    /// <summary>
    /// A shared table of the tests' module (a company list, as leave types): changed only by a process - the record chosen in a
    /// Dropdown (2026-12-05; Features/Engine/OpenedRecordTests, the tests' process Code/Kinds.cs). Name is required; Days and Note
    /// may be empty; IsDeleted marks one removed from use.
    /// </summary>
    [DataModel("6318db80-b9f5-4233-ba3a-0551504be68a")]
    public sealed class AbsenceKind
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Name { get; set; } = "";
        public int? Days { get; set; }
        [MaxLength(100)] public string? Note { get; set; }
        public bool IsDeleted { get; set; }
    }
}

namespace App.Tests.Code.Kinds
{
    /// <summary>
    /// The tests' process that changes one record of the shared AbsenceKind table, the code as the page designer writes it for "Write
    /// to a table…" → the record chosen in "Kind" (2026-12-05; docs/processes/writing-to-a-table.md "The record chosen in a
    /// Dropdown"): Start's Post-work opens the record chosen in Kind - a new one when none is chosen -, writes Name, Days and
    /// Removed (into IsDeleted) - never Note -, saves it and sets Kind to it. AbsenceKindRecord is the shared part
    /// (Saves/&lt;Table&gt;Record.cs, the opened-record shape). Its design is made once per test API with these Ids
    /// (CodedDesigns.KindsAsync): Start ("Send", no path: the process ends), the four fields editable on Start.
    /// </summary>
    [Process(KindEditProcess.Id)]
    public sealed class KindEditProcess : ProcessDefinition<KindEditForm>
    {
        public const string Id = "75c627ca-6b25-4371-a8f3-84ecbb3a8e2d";
        public const string StartId = "da2f4ec0-5c1e-4044-8537-7cb5e7d1f4a2";
        public const string KindId = "b95b2251-bb4b-477f-89e9-ca3b1ebe22a9";
        public const string NameId = "7d3d4cc3-e41b-4430-b195-a5cdbc1b5024";
        public const string DaysId = "67c089e2-8d5f-4bfd-abde-c73f1cbc9027";
        public const string RemovedId = "9a6b651a-357a-4be8-bb5c-b46b7d71d709";

        /// <summary>Post-work of "Start", as the page designer writes it for the record chosen in "Kind".</summary>
        [StepExit(StartId)] // the step's Id: "Start"
        public StepResult OnStartExit(StepRequest<KindEditForm> request)
        {
            // Saves this step's fields to the AbsenceKind table (Saves/AbsenceKindRecord.cs).
            var absenceKind = AbsenceKindRecord.Open(request.Context, request.Form.Kind);
            absenceKind.Name = request.Form.Name ?? absenceKind.Name;
            absenceKind.Days = (int?)request.Form.Days;
            absenceKind.IsDeleted = request.Form.Removed ?? absenceKind.IsDeleted;
            // bpm:fields AbsenceKind
            if (AbsenceKindRecord.Save(request.Context, absenceKind) is StepResult notSaved) return notSaved;
            request.Form.Kind = new Reference(absenceKind.Id, absenceKind.Name); // the Dropdown names the record saved (a new one too)
            return StepResult.Continue();
        }

        /// <summary>Puts a kind into the table as it was before any process changed it (args: name, note) - the tests' starting row.</summary>
        [Command("add")]
        public object Add(CommandRequest<KindEditForm> request) =>
            request.Context.Data.Set<App.Tests.Code.Shared.AbsenceKind>()
                .Add(new App.Tests.Code.Shared.AbsenceKind { Name = request.Arg<string>("name")!, Note = request.Arg<string>("note"), Days = 5 }).Id;

        /// <summary>A kind as the table holds it (args: id; null: none).</summary>
        [Command("kind", ReadOnly = true)]
        public object? Kind(CommandRequest<KindEditForm> request)
        {
            var id = request.Arg<Guid>("id");
            return request.Context.Data.Query<App.Tests.Code.Shared.AbsenceKind>().Where(k => k.Id == id)
                .Select(k => new KindRow(k.Name, k.Days, k.Note, k.IsDeleted)).FirstOrDefault();
        }

        /// <summary>How many kinds have a name (args: name).</summary>
        [Command("count", ReadOnly = true)]
        public object Count(CommandRequest<KindEditForm> request)
        {
            var name = request.Arg<string>("name")!;
            return request.Context.Data.Query<App.Tests.Code.Shared.AbsenceKind>().Count(k => k.Name == name);
        }

        /// <summary>The record a finished process's Kind names (args: process - its Id; null: none).</summary>
        [Command("chosen", ReadOnly = true)]
        public object? Chosen(CommandRequest<KindEditForm> request) => request.Context.FormOf<KindEditForm>(request.Arg<Guid>("process"))?.Kind;
    }

    /// <summary>A kind as the "kind" command answers it.</summary>
    public sealed record KindRow(string Name, int? Days, string? Note, bool IsDeleted);

    public sealed class KindEditForm
    {
        [Field(KindEditProcess.KindId)] public Reference? Kind { get; set; }
        [Field(KindEditProcess.NameId)] public string? Name { get; set; }
        [Field(KindEditProcess.DaysId)] public long? Days { get; set; }
        [Field(KindEditProcess.RemovedId)] public bool? Removed { get; set; }
    }

    // The shared part as the page designer writes it for the record chosen in a Dropdown (DataCode.OpenedRecord; a shared table by
    // its full name).

    /// <summary>The AbsenceKind record this process changes: the one chosen in a Dropdown of the form, or a new one when none is chosen.</summary>
    public static class AbsenceKindRecord
    {
        /// <summary>Opens the record chosen as it was last saved, or a new one when none is chosen; a press opens it once.</summary>
        public static global::App.Tests.Code.Shared.AbsenceKind Open(IFlowContext context, Reference? chosen) =>
            Opened.GetValue(context.Data, _ => chosen is null
                ? new global::App.Tests.Code.Shared.AbsenceKind { Id = Guid.NewGuid() } // none chosen: a new record
                : context.Data.Set<global::App.Tests.Code.Shared.AbsenceKind>().Find(chosen.Id) ?? new global::App.Tests.Code.Shared.AbsenceKind()); // not in the table: no Id, Save refuses it

        // The record each press of a button opened (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, global::App.Tests.Code.Shared.AbsenceKind> Opened = new();

        /// <summary>Saves the record and answers null; a chosen one not in the table, or a new one with a required column empty, is not saved.</summary>
        public static StepResult? Save(IFlowContext context, global::App.Tests.Code.Shared.AbsenceKind absenceKind)
        {
            if (absenceKind.Id == Guid.Empty)
                return NotSaved("The absence kind chosen is not there any more: choose another one.");
            var rows = context.Data.Set<global::App.Tests.Code.Shared.AbsenceKind>();
            if (rows.Find(absenceKind.Id) is not null)
            {
                rows.Update(absenceKind); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (string.IsNullOrEmpty(absenceKind.Name)) return NotSaved("Name must be filled.");
            rows.Add(absenceKind);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }

    /// <summary>
    /// A second process that reads the shared AbsenceKind table in a Dropdown (its choices as the page designer writes a Dropdown's
    /// for a shared table: by the table's full name, the removed ones left out). Its design: Start ("Send"), Kind on it.
    /// </summary>
    [Process(KindUseProcess.Id)]
    public sealed class KindUseProcess : ProcessDefinition<KindUseForm>
    {
        public const string Id = "c8c81b09-6f5d-490c-a20d-5957e87d2322";
        public const string KindId = "6e7e0243-6491-4ae6-b14b-83dcb564b29a";

        [Lookup(KindId)] // the field's Id: "Kind"
        public IEnumerable<LookupItem<KindUseForm>> KindChoices(LookupRequest<KindUseForm> request)
        {
            var typed = request.Query;
            return request.Context.Data.Query<global::App.Tests.Code.Shared.AbsenceKind>()
                .Where(r => !r.IsDeleted)
                .Where(r => r.Name.Contains(typed))
                .OrderBy(r => r.Name)
                .Take(50)
                .Select(r => new { r.Id, r.Name })
                .ToList()
                .Select(r => new LookupItem<KindUseForm>(new Reference(r.Id, r.Name), r.Name));
        }
    }

    public sealed class KindUseForm
    {
        [Field(KindUseProcess.KindId)] public Reference? Kind { get; set; }
    }
}
