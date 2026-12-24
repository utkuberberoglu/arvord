using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// What a warehouse is (user decision 2026-10-23): main, production, finished goods... Every warehouse has one
    /// (<see cref="Warehouse.WarehouseTypeId"/>); a type may have many warehouses. The name is unique among the types not
    /// deleted (Migrations/0001, 0015). The default warehouse's type is Main (Migrations/0013, 0015).
    /// </summary>
    [DataModel("74ce1e17-4e18-40c3-a08b-e52e5857a166")]
    public sealed class WarehouseType
    {
        public Guid Id { get; set; }
        [MaxLength(200)] public string Name { get; set; } = "";
        /// <summary>Soft delete: removed from use (kept for the warehouses that point to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
