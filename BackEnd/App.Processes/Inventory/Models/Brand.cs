using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Who makes an item (user decision 2026-10-23): a brand is entered once - its name is unique among the brands not
    /// deleted (Migrations/0019). An item points to its brand (<see cref="Item.BrandId"/>) and carries its model itself: one
    /// brand and model is one card.
    /// </summary>
    [DataModel("d63e0e54-43ad-451c-9354-3fb301960175")]
    public sealed class Brand
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        /// <summary>Soft delete: removed from use (kept for the items that point to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
