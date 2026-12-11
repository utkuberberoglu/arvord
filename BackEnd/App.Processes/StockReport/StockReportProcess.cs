using App.Sdk;

namespace App.Processes.StockReport
{
    /// <summary>
    /// "Stock report" (inventory and trade package; EXPERIENCE.md "Stock report", Decided Q9): the package's item list - how
    /// much is ready, where, and whether it is low or short. A row opens onto what the item is made of (its default recipe's
    /// parts, each with its own numbers and its own ▸: the one home of an item's structure). Fields/ the Find row's choices,
    /// Commands/ the list and its row buttons; "New item" at the right of the page header opens the Item card empty.
    /// Stock numbers are read through the module (App.Processes.Inventory: StockBook, WarehouseStock, Reordering).
    /// </summary>
    [Process("9c756352-0ea0-596a-98d1-7c04e285a73e")]
    [StartButton(typeof(ItemCard.ItemCardProcess), "New item")]
    public sealed partial class StockReportProcess : ProcessDefinition<StockReportFormData>
    {
    }
}
