using App.Sdk;

namespace App.Processes.ProductionReport
{
    /// <summary>
    /// "Production report" (inventory and trade package) process code, tied to the design by GUID: a report - its start page
    /// is the report, it starts nothing. Fields/ the Find row's choices and rules (Item, Period, Show; From and To only for a
    /// Custom period), Commands/ the list (the orders and, under one not finished, the parts set aside for it); ReportRules
    /// says what Period and Show mean. "New order" at the right of the header starts Produce, empty.
    /// </summary>
    [Process("6d100545-28d9-5e67-9d50-b6d24f8bec44")]
    [StartButton(typeof(Production.ProductionProcess), "New order")]
    public sealed partial class ProductionReportProcess : ProcessDefinition<ProductionReportFormData>
    {
    }
}
