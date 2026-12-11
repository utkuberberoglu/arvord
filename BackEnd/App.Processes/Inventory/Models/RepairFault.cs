using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A fault found in a repair (user decision 2026-10-23, Migrations/0020): which part (its brand and model are on its card),
    /// its lot - null when it has no label: then it is worked out from the production the product came out of -, why, and how
    /// many. A repair may find many; the same part may be found twice for two reasons, so no key on them. What faults say about
    /// a part model, a supplier or a product model is worked out from these rows and the productions' lists, not stored.
    /// </summary>
    [DataModel("75f4c106-a3a3-4287-a104-e72c76edfb6a")]
    public sealed class RepairFault
    {
        public Guid Id { get; set; }
        [References(typeof(Repair))] public Guid RepairId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(ItemLot))] public Guid? ItemLotId { get; set; }
        [References(typeof(RepairReason))] public Guid? RepairReasonId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
