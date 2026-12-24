using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// When an item should be ordered again, in one warehouse (user decision 2026-10-26, Migrations/0022): when what is there
    /// falls to ReorderLevel, order ReorderQuantity (null: not given). A setting, so it is not on Stock (which holds the
    /// numbers that change); an item once per warehouse.
    /// </summary>
    [DataModel("9c4e7ceb-af24-492a-923e-2b35c172f594"), Unique(nameof(ItemId), nameof(WarehouseId))]
    public sealed class ItemReorderLevel
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(Warehouse))] public Guid WarehouseId { get; set; }
        [Precision(19, 6)] public decimal ReorderLevel { get; set; }
        [Precision(19, 6)] public decimal? ReorderQuantity { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
