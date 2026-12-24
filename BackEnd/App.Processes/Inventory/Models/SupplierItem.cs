using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Which supplier sells which item (many-to-many), with the supplier's own code for it, how many days it takes to come
    /// (LeadTimeDays) and the least it sells (MinOrderQuantity, in the item's unit) - both null when not given (user decision
    /// 2026-10-26, Migrations/0022). Its prices are its supplier prices (SupplierPrice).
    /// </summary>
    [DataModel("40aa54be-87de-4384-8c32-42cce26aa00b"), Unique(nameof(CompanyId), nameof(ItemId))]
    public sealed class SupplierItem
    {
        public Guid Id { get; set; }
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [MaxLength(50)] public string? SupplierCode { get; set; }
        public int? LeadTimeDays { get; set; }
        [Precision(19, 6)] public decimal? MinOrderQuantity { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
