using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A place where items are kept (user decision 2026-10-12): the main warehouse, the production warehouse... An item's
    /// numbers are kept per warehouse (<see cref="Stock"/>). IsDefault: the one every stock change uses when none is
    /// chosen - with it alone the package works as with a single warehouse; there is exactly one (Migrations/0001). The
    /// name is unique among the warehouses not deleted. No code: a warehouse is chosen by its name. What it is (main,
    /// production...) is its type (<see cref="WarehouseType"/>, user decision 2026-10-23); where it is, its address
    /// (<see cref="Address"/>, null: not given; user decision 2026-10-26). There is one warehouse table: purchases, sales and
    /// productions carry no warehouse column (user decision 2026-10-26).
    /// </summary>
    [DataModel("24fa7f2d-9ad9-470e-b295-963d6099966f")]
    public sealed class Warehouse
    {
        public Guid Id { get; set; }
        [MaxLength(200)] public string Name { get; set; } = "";
        [References(typeof(WarehouseType))] public Guid WarehouseTypeId { get; set; }
        [References(typeof(Address))] public Guid? AddressId { get; set; }
        public bool IsDefault { get; set; }
        /// <summary>Soft delete: removed from use (kept for what points to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
