using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An item's shelf today in one warehouse: one row per item per warehouse (user decision 2026-10-12; it was one row per
    /// item). Written only by <see cref="StockBook"/>, in the same transaction as the process step that changes it.
    /// Ready: on the shelf, not set aside; never negative. Nothing worked out is stored here (user decision 2026-10-26,
    /// Migrations/0024): what is inside other items still here (Embedded) is worked out from the default recipes, what is set
    /// aside for productions (Reserved, until Migrations/0016 a column) is the lists of the productions not completed
    /// (ProductionItemPart), in the default warehouse; the total and an item's numbers over all its warehouses are added up
    /// when they are shown (<see cref="StockBook.NumbersOf(System.Guid)"/>, <see cref="StockBook.Totals"/>).
    /// </summary>
    [DataModel("09234c77-7cca-4a40-9d01-2ef0ea24d12b"), Unique(nameof(ItemId), nameof(WarehouseId))]
    public sealed class Stock
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(Warehouse))] public Guid WarehouseId { get; set; }
        [Precision(19, 6)] public decimal Ready { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
