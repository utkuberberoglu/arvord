using App.Sdk;

namespace App.Tests.Code.KindLists
{
    /// <summary>
    /// The tests' list of the shared AbsenceKind table with a row button and a start button, the code as the page designer writes it
    /// (2026-12-05; "Add a row button…" / "Add a start button…", docs/processes/commands-and-lists.md): the list's command only reads,
    /// its rows carry each one's record (AbsenceKind, its text as Kind card's Dropdown shows a record: the Name), and "Edit" opens Kind
    /// card with its Dropdown on the row's record; "New kind card" opens it empty. Their designs are made once per test API with these
    /// Ids (CodedDesigns.KindListsAsync): Kind list a report open to everyone, Kind card started only by its starter.
    /// </summary>
    [Process(KindListReport.Id)]
    [StartButton(typeof(KindCardProcess), "New kind card")]
    public sealed class KindListReport : ProcessDefinition<KindListForm>
    {
        public const string Id = "e6642488-cf52-4cbf-a608-2bd645b09a19";

        /// <summary>The rows of the page's list "kindList", from the AbsenceKind table.</summary>
        [Command("kindList", ReadOnly = true)] // the name the page calls it by: <bpm-list command="kindList">
        [RowAction(typeof(KindCardProcess), "Edit", Fill = "Kind=AbsenceKind")]
        public object KindList(CommandRequest<KindListForm> request)
        {
            return request.Context.Data.Query<global::App.Tests.Code.Shared.AbsenceKind>()
                .Select(r => new { r.Id, r.Name, r.Days, AbsenceKind = new Reference(r.Id, r.Name) })
                .ToList();
        }
    }

    public sealed class KindListForm
    {
    }

    /// <summary>
    /// The process that changes one AbsenceKind record: its Dropdown Kind offers every record - those removed from use last, marked - and
    /// fills Name and Days, as the page designer writes the choices of a Dropdown that opens the record a form changes.
    /// </summary>
    [Process(KindCardProcess.Id)]
    public sealed class KindCardProcess : ProcessDefinition<KindCardForm>
    {
        public const string Id = "1d0214e0-2caf-498f-bb61-e867aff17ced";
        public const string KindId = "9e48fedc-14e4-47d3-9d80-62143fd81f22";
        public const string NameId = "fb6ceff6-e2b2-4999-9714-ea0f7c7f9ae7";
        public const string DaysId = "9c5cce18-94a8-4ed8-bef9-b672856fe642";

        [Lookup(KindId)] // the field's Id: "Kind"
        public IEnumerable<LookupItem<KindCardForm>> KindChoices(LookupRequest<KindCardForm> request)
        {
            var typed = request.Query;
            return request.Context.Data.Query<global::App.Tests.Code.Shared.AbsenceKind>()
                .Where(r => r.Name.Contains(typed))
                .OrderBy(r => r.IsDeleted).ThenBy(r => r.Name)
                .Take(50) // the first 50 that match what is typed
                .Select(r => new { r.Id, r.Name, r.Days, r.IsDeleted })
                .ToList()
                .Select(r => new LookupItem<KindCardForm>(new Reference(r.Id, r.Name), r.Name, r.IsDeleted ? "Removed from use" : null)
                    .Fill(f => f.Name, r.Name)
                    .Fill(f => f.Days, r.Days));
        }
    }

    public sealed class KindCardForm
    {
        [Field(KindCardProcess.KindId)] public Reference? Kind { get; set; }
        [Field(KindCardProcess.NameId)] public string? Name { get; set; }
        [Field(KindCardProcess.DaysId)] public long? Days { get; set; }
    }
}
