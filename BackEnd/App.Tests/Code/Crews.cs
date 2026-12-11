using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Tests.Code.Crews
{
    /// <summary>
    /// The tests' process whose grid's rows are written to its own table, one table row per grid row (SDK 1.18, plan "Many rows
    /// from one form" phase 2; docs/processes/writing-to-a-table.md "A grid's rows"), the code as the page designer writes it: the
    /// grid "Members" (Name, Days) has a [RowId] row Id; Start's and Check's Post-work each hold the grid's loop - every grid row's
    /// CrewMember row opened by its Id, its columns set, saved, then the rows taken out of the grid taken out of the table
    /// (CrewMemberRows, the shared part, Saves/&lt;Table&gt;Rows.cs). "Approve"'s own code sets IsApproved on every row, as the
    /// Flow designer's ready code does, and Check's Post-work saves it. Its design is made once per test API with these Ids
    /// (CodedDesigns.CrewsAsync): Start ("Send") -> Check (the initiator: "Done", "Approve" - no path: the process ends); Members
    /// editable on both steps.
    /// </summary>
    [Process(CrewsProcess.Id)]
    public sealed partial class CrewsProcess : ProcessDefinition<CrewsForm>
    {
        public const string Id = "0b6f0e43-8c4d-4b21-9a43-7f1d2c5e8a91";
        public const string StartId = "c4a1e6d2-5b3f-4e8a-9c7d-2f6b1a0e3d54";
        public const string SendId = "e2d5b8c1-7a4f-4c3e-8b6d-9f0a1c2e3b65";
        public const string CheckId = "7f3c9a1e-2d4b-4f6a-8e5c-1b0d3a2f4e76";
        public const string DoneId = "91e4d7a2-6c3b-4a5f-9d8e-3c2b1a0f5e87";
        public const string ApproveId = "a5f8c2e3-9d1b-4e7a-8c6f-4d3e2b1a0f98";
        public const string MembersId = "b6a9d3f4-0e2c-4f8b-9d7a-5e4f3c2b1a09";
        public const string NameId = "c7b0e4a5-1f3d-4a9c-8e8b-6f5a4d3c2b1a";
        public const string DaysId = "d8c1f5b6-2a4e-4b0d-9f9c-7a6b5e4d3c2b";

        /// <summary>Post-work of "Start": runs when the step is left, whatever the action - after the action's own code, before the paths.</summary>
        [StepExit(StartId)] // the step's Id: "Start"
        public StepResult OnStartExit(StepRequest<CrewsForm> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            // To stop the action, return StepResult.Reject("your sentence"): the person sees the sentence and nothing is saved.

            // Saves each row of "Members" to the CrewMember table and takes out the rows taken out of it (Saves/CrewMemberRows.cs).
            var number = 0;
            foreach (var row in request.Form.Members ?? [])
            {
                number++;
                var crewMember = CrewMemberRows.Open(request.Context, row.RowId);
                crewMember.Name = row.Name ?? crewMember.Name;
                crewMember.Days = (int?)row.Days ?? crewMember.Days;
                // bpm:fields CrewMember
                if (CrewMemberRows.Save(request.Context, crewMember, number) is StepResult notSaved) return notSaved;
            }
            CrewMemberRows.RemoveGone(request.Context, request.Form.Members?.Select(row => row.RowId));
            return StepResult.Continue();
        }

        /// <summary>Post-work of "Check": the same loop - a row changed, added or taken out on Check follows in the table.</summary>
        [StepExit(CheckId)] // the step's Id: "Check"
        public StepResult OnCheckExit(StepRequest<CrewsForm> request)
        {
            // Saves each row of "Members" to the CrewMember table and takes out the rows taken out of it (Saves/CrewMemberRows.cs).
            var number = 0;
            foreach (var row in request.Form.Members ?? [])
            {
                number++;
                var crewMember = CrewMemberRows.Open(request.Context, row.RowId);
                crewMember.Name = row.Name ?? crewMember.Name;
                crewMember.Days = (int?)row.Days ?? crewMember.Days;
                // bpm:fields CrewMember
                if (CrewMemberRows.Save(request.Context, crewMember, number) is StepResult notSaved) return notSaved;
            }
            CrewMemberRows.RemoveGone(request.Context, request.Form.Members?.Select(row => row.RowId));
            return StepResult.Continue();
        }

        /// <summary>Runs when "Approve" is taken on "Check", before the step's Post-work (the Flow designer's ready code, one line written).</summary>
        [Action(ApproveId)] // the action's Id: "Check" -> "Approve"
        public ActionResult OnCheckApprove(ActionRequest<CrewsForm> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            foreach (var row in request.Form.Members ?? [])
            {
                var crewMember = CrewMemberRows.Open(request.Context, row.RowId);
                crewMember.IsApproved = true;
            }

            // The step's Post-work (Steps/OnCheckExit.cs) saves the CrewMember rows after this code, with the step's columns.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }

        /// <summary>A process's CrewMember rows, by name (args: process - its Id).</summary>
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<CrewsForm> request)
        {
            var id = Guid.Parse(request.Arg<string>("process")!);
            return request.Context.Data.Query<CrewMember>().Where(m => m.ProcessId == id).OrderBy(m => m.Name)
                .Select(m => new CrewRow(m.Id, m.Name, m.Days, m.IsApproved)).ToList();
        }

        /// <summary>How many CrewMember rows of any process have a name (args: name).</summary>
        [Command("count", ReadOnly = true)]
        public object Count(CommandRequest<CrewsForm> request)
        {
            var name = request.Arg<string>("name")!;
            return request.Context.Data.Query<CrewMember>().Count(m => m.Name == name);
        }
    }

    /// <summary>A CrewMember row as the "rows" command answers it.</summary>
    public sealed record CrewRow(Guid Id, string Name, int Days, bool? IsApproved);

    public sealed class CrewsForm
    {
        [Field(CrewsProcess.MembersId)] public List<MembersRow>? Members { get; set; }

        public sealed class MembersRow
        {
            /// <summary>The row's Id: kept from step to step; the table row written from this row has the same Id.</summary>
            [RowId]
            public Guid RowId { get; set; }

            [Field(CrewsProcess.NameId)] public string? Name { get; set; }
            [Field(CrewsProcess.DaysId)] public long? Days { get; set; }
        }
    }

    /// <summary>A member of a process's crew: one per row of its grid; ProcessId says whose rows these are. Name is required.</summary>
    [DataModel("e9d2a6c7-3b5f-4c1e-8a0d-8b7c6f5e4d3c")]
    public sealed class CrewMember
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid ProcessId { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        public int Days { get; set; }
        public bool? IsApproved { get; set; }
    }

    // The shared part as the page designer writes it (DataCode.Rows).

    /// <summary>
    /// This process's CrewMember rows: one per row of the grid "Members" (request.Form.Members) - a row's Id is its grid row's Id (RowId). A
    /// step's Post-work (Steps/On&lt;Step&gt;Exit.cs) opens each grid row's row, sets the columns chosen for that step and saves it,
    /// then takes out the rows whose grid row is gone - the page designer writes those lines; an action's own code opens the same
    /// rows and sets what its button changes. Written by the page designer; yours to change.
    /// </summary>
    public static class CrewMemberRows
    {
        /// <summary>
        /// Opens the row of a grid row: as it was last saved, or a new one while it has none. A press of a button reads this
        /// process's rows once: the action's code and the step's Post-work get the same rows, so what the action sets is saved
        /// with the step's columns.
        /// </summary>
        public static CrewMember Open(IFlowContext context, Guid rowId)
        {
            var rows = Read(context);
            if (!rows.TryGetValue(rowId, out var crewMember))
                rows[rowId] = crewMember = new CrewMember { Id = rowId, ProcessId = context.InstanceId };
            return crewMember;
        }

        /// <summary>
        /// Saves the row and answers null. A new row is saved only with every required column filled: when one is empty,
        /// Save answers why, with the grid row's number, and the step returns that answer - the person sees the sentence on
        /// the page and nothing is saved.
        /// </summary>
        public static StepResult? Save(IFlowContext context, CrewMember crewMember, int number)
        {
            var rows = context.Data.Set<CrewMember>();
            if (rows.Find(crewMember.Id) is not null)
            {
                rows.Update(crewMember); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (string.IsNullOrEmpty(crewMember.Name)) return NotSaved(number, "Name must be filled.");
            if (crewMember.Days == default) return NotSaved(number, "Days must be filled.");
            rows.Add(crewMember);
            return null;
        }

        /// <summary>
        /// Takes out this process's rows whose grid row was taken out of "Members" (deleted from the table); rowIds: the
        /// Ids of the grid's rows now. To keep them, change the lines below - or take this call out of the step's Post-work.
        /// </summary>
        public static void RemoveGone(IFlowContext context, IEnumerable<Guid>? rowIds)
        {
            var kept = (rowIds ?? []).ToHashSet();
            var rows = Read(context);
            foreach (var gone in rows.Values.Where(r => !kept.Contains(r.Id)).ToList())
            {
                context.Data.Set<CrewMember>().Remove(gone.Id); // deleted from the table - refused while another row points to it
                rows.Remove(gone.Id);
            }
        }

        // This process's rows each press of a button read (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, Dictionary<Guid, CrewMember>> Opened = new();

        private static Dictionary<Guid, CrewMember> Read(IFlowContext context) =>
            Opened.GetValue(context.Data, _ => context.Data.Query<CrewMember>()
                .Where(r => r.ProcessId == context.InstanceId)
                .ToDictionary(r => r.Id));

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(int number, string sentence) => StepResult.Reject($"Members, row {number}: {sentence}");
    }
}
