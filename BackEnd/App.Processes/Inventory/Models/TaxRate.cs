using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A tax the company defines itself (user decisions 2026-10-26, Migrations/0022, and 2026-11-25, Migrations/0030): any name
    /// it types ("KDV %20", "GST 5%", "Sales tax 8.875%") and a rate, 0-100 with up to four decimals (PERCENT is a T-SQL
    /// keyword). The package builds in no country's tax. An item points to its default tax (<see cref="Item.TaxRateId"/>), a
    /// purchase's or a sale's line to its own (<see cref="PurchaseLine.TaxRateId"/>, <see cref="SaleLine.TaxRateId"/>); the
    /// rate is kept here only. A tax a line uses never changes - a different name or rate is a new tax -, so an old document
    /// reads as it was issued; only <see cref="Taxes"/> writes this table. The name is unique among the taxes in use.
    /// </summary>
    [DataModel("1ae604b8-9d5d-42b2-9ab5-55ed64ca9e42")]
    public sealed class TaxRate
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        [Precision(7, 4)] public decimal Percentage { get; set; }
        /// <summary>Soft delete: taken out of use (kept for the lines and items that point to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
