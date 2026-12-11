using App.Sdk;

namespace App.Tests.Code.RowReports
{
    /// <summary>
    /// The tests' report whose rows open another report (BackEnd/CLAUDE.md "Background processes", 2026-11-25): Items lists
    /// items, each row's "History" button opens Item history for that item - a report that is a background process too, so it
    /// is not in the menu and is opened only from the row. Their designs are made once per test API with these Ids
    /// (CodedDesigns.RowReportsAsync).
    /// </summary>
    [Process(ItemsReport.Id)]
    public sealed class ItemsReport : ProcessDefinition<ItemsForm>
    {
        public const string Id = "ef5f36b1-2fc0-4fdc-9db3-94684ed138b9";

        // The report's rows; each opens its item's history with the item's code filled.
        [Command("items", ReadOnly = true)]
        [RowAction(typeof(ItemHistoryReport), "History", Fill = "Code=Code")]
        public object Items(CommandRequest<ItemsForm> request) => new[] { new { Code = "A-1" } };
    }

    public sealed class ItemsForm
    {
    }

    /// <summary>Opened only from a row of Items: a report (IsReport) and a background process (IsBackground).</summary>
    [Process(ItemHistoryReport.Id)]
    public sealed class ItemHistoryReport : ProcessDefinition<ItemHistoryForm>
    {
        public const string Id = "ec207aad-8f7f-4c57-8724-0885d1a5b19d";
        public const string CodeId = "afbf09a0-20a5-4f39-9cf7-a43dbee3121b";
    }

    public sealed class ItemHistoryForm
    {
        [Field(ItemHistoryReport.CodeId)] public string? Code { get; set; }
    }
}
