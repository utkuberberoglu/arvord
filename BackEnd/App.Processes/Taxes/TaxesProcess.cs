using App.Sdk;

namespace App.Processes.Taxes
{
    /// <summary>
    /// "Taxes" (inventory and trade package; owner's decision 2026-11-25): a report in the Products menu - the taxes the company
    /// defines itself, any number of them, each a name it types and a rate ("KDV %20", "GST 5%", "Sales tax 8.875%"). The package
    /// builds in no country's tax; a company that defines none sees nothing about tax elsewhere. The list shows each tax's rate,
    /// how many items have it as their default and how many purchase and sale lines use it; Edit and "New tax" open the page's
    /// dialog (name, rate, remove from use), saved by the page's "save" command - the Warehouses page's shape. Every rule (the
    /// name, the rate, a tax a line uses never changing - a different name or rate becomes a new tax and the old one is taken out
    /// of use -, taking one out of use) is the module's Inventory.Taxes; this page only calls it. Its form is the Find row and the
    /// dialog's fields; Tax is the one a row's Edit opens (the dialog opens by itself when the page comes with it filled).
    /// The module's class is always written Inventory.Taxes here: inside App.Processes.* a bare Taxes is this folder's namespace.
    /// Commands/ the list, the dialog's values and Save.
    /// </summary>
    [Process("1e3bad20-5d5c-46a7-83b3-383e6ae8cf08")]
    public sealed partial class TaxesProcess : ProcessDefinition<TaxesFormData>
    {
    }
}
