using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Why something failed, as a list (user decision 2026-10-23, Migrations/0020): burnt, cracked, software, misuse, no fault
    /// found... - so faults can be counted by reason. A plain list; the name is unique among the reasons not deleted. Used by a
    /// repair (<see cref="Repair.RepairReasonId"/>, when no part is at fault) and by each fault (<see cref="RepairFault"/>).
    /// </summary>
    [DataModel("8528efba-0bd3-47c7-82fb-d9affdab3444")]
    public sealed class RepairReason
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        /// <summary>Soft delete: removed from use (kept for the repairs that point to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
