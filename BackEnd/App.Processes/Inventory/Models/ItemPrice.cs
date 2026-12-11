using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An item's price on a price list (user decision 2026-10-26, Migrations/0022): for one of the item's own unit, in the
    /// list's currency; an item once per list. Only today's price is kept - a sale keeps the price it was agreed at
    /// (SaleLine.UnitPrice), so no dates here.
    /// </summary>
    [DataModel("ca59dba9-805e-40a3-b57d-d1f2042f108b"), Unique(nameof(PriceListId), nameof(ItemId))]
    public sealed class ItemPrice
    {
        public Guid Id { get; set; }
        [References(typeof(PriceList))] public Guid PriceListId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [Precision(18, 4)] public decimal UnitPrice { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
