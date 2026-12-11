using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Another unit an item can be bought, sold or counted in (user decision 2026-10-26, Migrations/0022): one of UnitOfMeasure
    /// is Factor of the item's own unit (1 box = 12 pcs: box, 12). Quantities are still stored in the item's own unit only - a
    /// quantity typed in this unit is turned into it when it is taken, so no line carries a unit of its own. The item's own
    /// unit has no row here; a unit once per item.
    /// </summary>
    [DataModel("28261557-f7d3-4059-a7b2-1702515ecd1d"), Unique(nameof(ItemId), nameof(UnitOfMeasureId))]
    public sealed class ItemUnitConversion
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(UnitOfMeasure))] public Guid UnitOfMeasureId { get; set; }
        [Precision(19, 6)] public decimal Factor { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
