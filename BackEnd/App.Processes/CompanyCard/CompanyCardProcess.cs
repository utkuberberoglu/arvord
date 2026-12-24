using App.Sdk;

namespace App.Processes.CompanyCard
{
    /// <summary>
    /// "Company" (inventory and trade package) process code, tied to the design by GUID: one company's record - who it is, its
    /// people, its addresses, its terms and its registration (EXPERIENCE.md "Company"; a background process opened from
    /// Companies by Edit and New company, not a menu item; Save ends it at once and the page goes back to the list). The folder
    /// is not called Company: its namespace would hide the Company table class from every process. Fields/ holds the choices
    /// and what the page works out, Commands/ the closed sections' summaries, Saves/ the Save.
    /// </summary>
    [Process("3797f96d-8fd1-4aed-a62f-e66fe9f74b5c")]
    public sealed partial class CompanyCardProcess : ProcessDefinition<CompanyCardFormData>
    {
    }
}
