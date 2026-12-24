using App.Sdk;

namespace App.Processes.PriceLists
{
    /// <summary>
    /// "Price lists" (inventory and trade package, 2026-11-25): a report in the Sales menu - the price lists in use (a name and
    /// a currency: <see cref="Inventory.PriceList"/> has nothing else), with how many items have a price in each and how many
    /// companies get it; a row opens onto that list's item prices, read only (an item's sale prices are entered on its Item card,
    /// a company's list on its Company page). Edit and "New price list" open the page's dialog (name, currency, remove from use),
    /// saved by the page's "save" command - the Warehouses page's shape. No default list, exchange rates or validity dates: the
    /// tables have none. What uses a list and what stops a change is the module's <see cref="Inventory.PriceListUse"/>. Its form is the Find row and the
    /// dialog's fields; PriceList is the one a row's Edit opens (the dialog opens by itself when the page comes with it filled).
    /// Commands/ the list and its prices, the dialog's values and Save, Fields/ the choices.
    /// </summary>
    [Process("dba9226e-a1c1-4783-baf9-c51d5c4ecc21")]
    public sealed partial class PriceListsProcess : ProcessDefinition<PriceListsFormData>
    {
    }
}
