using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Tests.Code.OtherTables
{
    /// <summary>
    /// The tests' process that uses another process's tables (2026-12-06, owner's decision: a table stays in the process that made it,
    /// any other process reads and writes it): the tests' Leaves process's LeaveKind, whose class lists its absences - a back-list to
    /// another Leaves table, the owner's LeaveTypes.leaves shape. Its code is as the page designer writes it for the record chosen in a
    /// Dropdown of another process's table (the class by its full name): Start's Post-work opens the kind chosen in Kind - a new one
    /// when none is chosen -, writes Name, saves it and sets Kind to it; Kind's choices are every kind. Its own table KindNote points
    /// to LeaveKind ([References] to the other process's class), so the product makes that foreign key. Its design is made once per
    /// test API with these Ids (CodedDesigns.OtherTablesAsync): Start ("Send", no path: the process ends), Kind and Name on it.
    /// </summary>
    [Process(OtherTablesProcess.Id)]
    public sealed class OtherTablesProcess : ProcessDefinition<OtherTablesForm>
    {
        public const string Id = "a5fe28df-5d5b-457c-aceb-0430b64a0cd6";
        public const string StartId = "2cb14347-1752-4c81-95ba-d2f1c077135b";
        public const string KindId = "60f7df65-287b-4452-93bf-bcd0b6d21d7a";
        public const string NameId = "ba99855f-ec8b-41ff-a0fc-28d4ce2145ed";

        /// <summary>Post-work of "Start", as the page designer writes it for the record chosen in "Kind".</summary>
        [StepExit(StartId)] // the step's Id: "Start"
        public StepResult OnStartExit(StepRequest<OtherTablesForm> request)
        {
            // Saves this step's fields to the LeaveKind table (Saves/LeaveKindRecord.cs).
            var leaveKind = LeaveKindRecord.Open(request.Context, request.Form.Kind);
            leaveKind.Name = request.Form.Name ?? leaveKind.Name;
            // bpm:fields LeaveKind
            if (LeaveKindRecord.Save(request.Context, leaveKind) is StepResult notSaved) return notSaved;
            request.Form.Kind = new Reference(leaveKind.Id, leaveKind.Name); // the Dropdown names the record saved (a new one too)
            return StepResult.Continue();
        }

        /// <summary>The choices of "Kind": LeaveKind rows of the Leaves process, searched as the person types - the record the form changes.</summary>
        [Lookup(KindId)] // the field's Id: "Kind"
        public IEnumerable<LookupItem<OtherTablesForm>> KindChoices(LookupRequest<OtherTablesForm> request)
        {
            var typed = request.Query;
            return request.Context.Data.Query<global::App.Tests.Code.Leaves.LeaveKind>()
                .Where(r => r.Name.Contains(typed))
                .OrderBy(r => r.Name)
                .Take(50)
                .Select(r => new { r.Id, r.Name })
                .ToList()
                .Select(r => new LookupItem<OtherTablesForm>(new Reference(r.Id, r.Name), r.Name));
        }

        /// <summary>A note on a kind, in this process's own table, which points to the other process's (args: kind). Answers its Id.</summary>
        [Command("note")]
        public object Note(CommandRequest<OtherTablesForm> request) =>
            request.Context.Data.Set<KindNote>().Add(new KindNote { KindId = request.Arg<Guid>("kind"), Text = "noted" }).Id;

        /// <summary>A kind as the other process's table holds it, its list of absences loaded through its navigation (args: id; null: none).</summary>
        [Command("kind", ReadOnly = true)]
        public object? Kind(CommandRequest<OtherTablesForm> request)
        {
            var id = request.Arg<Guid>("id");
            var kind = request.Context.Data.Query<global::App.Tests.Code.Leaves.LeaveKind>().Include("Absences").SingleOrDefault(k => k.Id == id);
            return kind is null ? null : new KindSeen(kind.Name, kind.Absences.Select(a => a.Who).OrderBy(w => w).ToList());
        }

        /// <summary>The record a finished process's Kind names (args: process - its Id; null: none).</summary>
        [Command("chosen", ReadOnly = true)]
        public object? Chosen(CommandRequest<OtherTablesForm> request) => request.Context.FormOf<OtherTablesForm>(request.Arg<Guid>("process"))?.Kind;
    }

    /// <summary>A kind as the "kind" command answers it: its name and who its absences are.</summary>
    public sealed record KindSeen(string Name, List<string> Absences);

    public sealed class OtherTablesForm
    {
        [Field(OtherTablesProcess.KindId)] public Reference? Kind { get; set; }
        [Field(OtherTablesProcess.NameId)] public string? Name { get; set; }
    }

    /// <summary>A note on a kind of the Leaves process: this process's table pointing to another process's.</summary>
    [DataModel("5e9ebd62-08fb-420c-ac8d-662540f33283")]
    public sealed class KindNote
    {
        public Guid Id { get; set; }
        [References(typeof(App.Tests.Code.Leaves.LeaveKind))] public Guid KindId { get; set; }
        [MaxLength(50)] public string Text { get; set; } = "";
    }

    // The shared part as the page designer writes it for the record chosen in a Dropdown (DataCode.OpenedRecord; another process's
    // table by its full name).

    /// <summary>The LeaveKind record this process changes: the one chosen in a Dropdown of the form, or a new one when none is chosen.</summary>
    public static class LeaveKindRecord
    {
        /// <summary>Opens the record chosen as it was last saved, or a new one when none is chosen; a press opens it once.</summary>
        public static global::App.Tests.Code.Leaves.LeaveKind Open(IFlowContext context, Reference? chosen) =>
            Opened.GetValue(context.Data, _ => chosen is null
                ? new global::App.Tests.Code.Leaves.LeaveKind { Id = Guid.NewGuid() } // none chosen: a new record
                : context.Data.Set<global::App.Tests.Code.Leaves.LeaveKind>().Find(chosen.Id) ?? new global::App.Tests.Code.Leaves.LeaveKind()); // not in the table: no Id, Save refuses it

        // The record each press of a button opened (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, global::App.Tests.Code.Leaves.LeaveKind> Opened = new();

        /// <summary>Saves the record and answers null; a chosen one not in the table, or a new one with a required column empty, is not saved.</summary>
        public static StepResult? Save(IFlowContext context, global::App.Tests.Code.Leaves.LeaveKind leaveKind)
        {
            if (leaveKind.Id == Guid.Empty)
                return NotSaved("The leave kind chosen is not there any more: choose another one.");
            var rows = context.Data.Set<global::App.Tests.Code.Leaves.LeaveKind>();
            if (rows.Find(leaveKind.Id) is not null)
            {
                rows.Update(leaveKind); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (string.IsNullOrEmpty(leaveKind.Name)) return NotSaved("Name must be filled.");
            rows.Add(leaveKind);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }
}
