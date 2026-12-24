using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// What a production was sent for one of its items (user decision 2026-10-23): which item - the recipe's or an alternate
    /// - and how many, on the last level (a part with parts of its own is made in the production). Written when the
    /// production is sent and never changed: it is that moment's fact, not a copy of the recipe, so a later change of the
    /// recipe does not touch it and nothing here points to a recipe line. ReplacesItemId: the recipe's item an alternate
    /// went instead of (null: the recipe's own). While the production is not completed its parts are set aside - what
    /// Stock.Reserved held until Migrations/0016 (<see cref="StockBook.ReservedOf"/>).
    /// ItemLotId: which lot of it went (user decision 2026-10-23, Migrations/0019); choosing one is not required - null: not
    /// chosen. A part may go from several lots, a row each, and once with no lot chosen; a lot is always a lot of this item
    /// (the key (ItemLotId, ItemId) -> ItemLot). Through it a product's lot or serial reaches its parts' lots, and their suppliers.
    /// </summary>
    [DataModel("719888cc-185f-4b77-9a3c-223d08d1a0d3"), Unique(nameof(ProductionItemId), nameof(ItemId), nameof(ItemLotId))]
    public sealed class ProductionItemPart
    {
        public Guid Id { get; set; }
        [References(typeof(ProductionItem))] public Guid ProductionItemId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(Item))] public Guid? ReplacesItemId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        [References(typeof(ItemLot))] public Guid? ItemLotId { get; set; }
    }
}
