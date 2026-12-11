using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A part taken from the warehouse for a repair (user decision 2026-10-23, Migrations/0020): which item, its lot (choosing
    /// one is not required - null: not chosen; it must be a lot of this item), how many. Written only by
    /// <see cref="StockBook.UseInRepair"/>, which takes it off the shelf in the same transaction; taking the same part and lot
    /// again adds to its row. A product's parts after a repair are worked out: its production's list, the faults found
    /// (<see cref="RepairFault"/>) and these.
    /// </summary>
    [DataModel("ca5cf745-5284-4ed7-97d5-f96aa3e2706d"), Unique(nameof(RepairId), nameof(ItemId), nameof(ItemLotId))]
    public sealed class RepairPart
    {
        public Guid Id { get; set; }
        [References(typeof(Repair))] public Guid RepairId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(ItemLot))] public Guid? ItemLotId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
