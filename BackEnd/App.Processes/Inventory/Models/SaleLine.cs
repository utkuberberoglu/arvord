using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// One item of a sale, the same shape as a purchase's line (user decision 2026-10-26, Migrations/0027): the quantity in
    /// the item's unit, the unit price agreed, DiscountPercent as it was agreed (0-100; empty: none given), its tax (TaxRateId,
    /// empty: none; Migrations/0030 - the rate is the tax's own, never copied here) and UnitCost, what one cost that day (for
    /// the margin; empty: not known) - kept on the line because they change later; the amounts and totals are worked out, not
    /// stored.
    /// </summary>
    [DataModel("8d2b7e4c-1a63-4f95-b0d8-6c3e9a2f7b14"), Unique(nameof(SaleId), nameof(ItemId))]
    public sealed class SaleLine
    {
        public Guid Id { get; set; }
        [References(typeof(Sale))] public Guid SaleId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        [Precision(18, 4)] public decimal UnitPrice { get; set; }
        [Precision(5, 2)] public decimal? DiscountPercent { get; set; }
        /// <summary>The line's tax (null: none); it keeps it after the tax is taken out of use (<see cref="Taxes"/>).</summary>
        [References(typeof(TaxRate))] public Guid? TaxRateId { get; set; }
        [Precision(18, 4)] public decimal? UnitCost { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
