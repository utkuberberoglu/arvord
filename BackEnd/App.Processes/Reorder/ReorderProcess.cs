using App.Sdk;

namespace App.Processes.Reorder
{
    /// <summary>
    /// "Reorder suggestions" (inventory and trade package) report code, tied to the design by GUID: what is at or below its
    /// reorder level in a warehouse and what to order of it from whom (Inventory.Reordering, the one rule), short first, then
    /// low, then what open orders already cover; Order opens Buy filled with the supplier, the item, the suggested quantity
    /// and the supplier's price, Make opens Produce for an item made here. Fields/ holds the Find row's rules, Commands/ the
    /// list. (The folder is not named Reordering: a folder named like a module class hides that class from every process.)
    /// </summary>
    [Process("ccab362b-58c1-4bd4-9ae5-0aedc1b10618")]
    public sealed partial class ReorderProcess : ProcessDefinition<ReorderFormData>
    {
    }
}
