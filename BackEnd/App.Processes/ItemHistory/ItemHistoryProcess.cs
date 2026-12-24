using App.Sdk;

namespace App.Processes.ItemHistory
{
    /// <summary>
    /// "Item history" (inventory and trade package; EXPERIENCE.md "Item history", Decided Q18): a report opened only from a
    /// Stock report row's History (a background report: not in the menu), the item filled. Every receipt, delivery,
    /// production, transfer, repair and count of one item, newest first, with the item's Ready in every warehouse right after
    /// each - worked out on read, back from what is Ready now (Inventory.ItemMoves), never stored. Fields/ the Find row's
    /// choices, Commands/ the list.
    /// </summary>
    [Process("73065b10-29f5-4493-bf68-cf69132d8176")]
    public sealed partial class ItemHistoryProcess : ProcessDefinition<ItemHistoryFormData>
    {
    }
}
