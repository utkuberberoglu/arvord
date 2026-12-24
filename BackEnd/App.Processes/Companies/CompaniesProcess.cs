using App.Processes.CompanyCard;
using App.Sdk;

namespace App.Processes.Companies
{
    /// <summary>
    /// "Companies" (inventory and trade package) process code, tied to the design by GUID: the list of customers and suppliers
    /// (EXPERIENCE.md "Companies" - a list only since 2026-11-25). A company opens in Company (Edit; "New company" at the right
    /// of the page header); its orders are in the Sales and Purchase reports, opened filtered from its row. Fields/ holds the
    /// Find row's choices, Commands/ the list.
    /// </summary>
    [Process("ef9ed64c-dbc0-5e48-ad67-c26dba1a9e03")]
    [StartButton(typeof(CompanyCardProcess), "New company")]
    public sealed partial class CompaniesProcess : ProcessDefinition<CompaniesFormData>
    {
    }
}
