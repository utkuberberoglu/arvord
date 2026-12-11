using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// What kind of activity a <see cref="CompanyActivity"/> is (user decision 2026-10-26, Migrations/0029): call, visit,
    /// email, note, task... A list; the name is unique among the types not deleted.
    /// </summary>
    [DataModel("5946dc7a-e1e1-499d-b400-a01d57b8076f")]
    public sealed class ActivityType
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
