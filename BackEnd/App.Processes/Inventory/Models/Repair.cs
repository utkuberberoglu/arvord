using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A product brought in for repair (user decision 2026-10-23, Migrations/0020): its Id is the repair process's, as a
    /// purchase's, a sale's or a production's is - so its state, when it was opened, who diagnosed and who closed it are the
    /// process's own record, and the complaint is in its form. ItemId: the product's model; ItemLotId: its serial (or lot) -
    /// null when not known; it must be a lot of this item. CompanyId: who brought it in (null: not given) - who it was sold
    /// to is read from its delivery (ItemLotDelivery), and may be someone else. RepairReasonId: the reason when no part is at
    /// fault (software, misuse, no fault found...); what was found faulty is <see cref="RepairFault"/>, what was taken from the
    /// warehouse for it <see cref="RepairPart"/>. Under warranty or not is worked out (its delivery and the item's
    /// WarrantyMonths), not stored.
    /// </summary>
    [DataModel("e3d0f53e-8b6f-4374-b31e-ef3a8838e4e8")]
    public sealed class Repair
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(ItemLot))] public Guid? ItemLotId { get; set; }
        [References(typeof(Company))] public Guid? CompanyId { get; set; }
        [References(typeof(RepairReason))] public Guid? RepairReasonId { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
