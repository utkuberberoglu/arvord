using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Where a lead or an opportunity came from (user decision 2026-10-26, Migrations/0028): web, referral, trade show... A
    /// list, so where customers come from can be counted; the name is unique among the sources not deleted.
    /// </summary>
    [DataModel("6752b305-567c-4128-ae9f-f6d6a1f16257")]
    public sealed class LeadSource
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
