using App.Processes.Sale;
using App.Sdk;

namespace App.Processes.SalesReport
{
    /// <summary>
    /// "Sales report" (inventory and trade package) process code, tied to the design by GUID: every sale with where it is,
    /// its lines under it (EXPERIENCE.md "Sales report", the Purchase report's twin). Fields/ holds the Find row's choices,
    /// Commands/ the list; "New sale" at the right of the page header opens Sale empty.
    /// </summary>
    [Process("2c015c55-9997-5ab5-a010-bd12b0a7d8f7")]
    [StartButton(typeof(SaleProcess), "New sale")]
    public sealed partial class SalesReportProcess : ProcessDefinition<SalesReportFormData>
    {
    }
}
