using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A list of sale prices (user decision 2026-10-26, Migrations/0022): retail, dealer, export... in one currency
    /// (CurrencyId, Migrations/0027); its prices are <see cref="ItemPrice"/>. A company may get its own list
    /// (Company.PriceListId). Purchase prices are not here - they are the suppliers' prices (<see cref="SupplierPrice"/>) - and
    /// a sale keeps the price it was agreed at (SaleLine.UnitPrice). The name is unique among the lists not deleted.
    /// </summary>
    [DataModel("32066a65-ad14-479e-bd7f-398b0127a937")]
    public sealed class PriceList
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        [References(typeof(Currency))] public Guid CurrencyId { get; set; }
        /// <summary>Soft delete: removed from use; its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
