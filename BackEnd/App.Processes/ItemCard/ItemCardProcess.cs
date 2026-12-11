using App.Sdk;

namespace App.Processes.ItemCard
{
    /// <summary>
    /// "Item" (inventory and trade package) process code, tied to the design by GUID: the item card - a record form that ends
    /// at its start (Save). Saves/ writes the card to the module's tables (App.Processes.Inventory; stock numbers only through
    /// StockBook), Fields/ the fields' choices and the columns the code works out, Commands/ what the page reads beside the
    /// fields (the closed sections' summaries, why it cannot be removed). Opened from the menu (a new item), from Stock
    /// report's "New item" and from its rows' "Edit" (the code filled, so everything is filled).
    /// </summary>
    [Process("bb088781-2970-52d1-ae17-c7b931224d29")]
    public sealed partial class ItemCardProcess : ProcessDefinition<ItemCardFormData>
    {
    }
}
