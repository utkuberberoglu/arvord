using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Why an opportunity was lost (user decision 2026-10-26, Migrations/0028): price, competitor, no budget... A list, so
    /// losses can be counted by reason; the name is unique among the reasons not deleted.
    /// </summary>
    [DataModel("1fb063ea-6a99-4961-86f0-28daf7c5dba6")]
    public sealed class OpportunityLostReason
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        /// <summary>Soft delete: removed from use (kept for what points to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
