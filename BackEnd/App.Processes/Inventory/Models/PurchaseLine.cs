using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// One item of a purchase, the same shape as a sale's line (user decision 2026-10-26, Migrations/0027): the quantity in the
    /// item's unit, the unit price agreed, DiscountPercent as it was agreed (0-100; empty: none given) and its tax (TaxRateId,
    /// empty: none; Migrations/0030 - the rate is the tax's own, never copied here) - the amounts and totals are worked out,
    /// not stored. SupplierPriceId: the supplier's price it was chosen from (its price may have been bargained, so the two are
    /// different facts; until 2026-10-26 QuoteId).
    /// </summary>
    [DataModel("bafcd6bd-7a7b-4533-87a6-ef046a628bad"), Unique(nameof(PurchaseId), nameof(ItemId))]
    public sealed class PurchaseLine
    {
        public Guid Id { get; set; }
        [References(typeof(Purchase))] public Guid PurchaseId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        [Precision(18, 4)] public decimal UnitPrice { get; set; }
        [Precision(5, 2)] public decimal? DiscountPercent { get; set; }
        /// <summary>The line's tax (null: none); it keeps it after the tax is taken out of use (<see cref="Taxes"/>).</summary>
        [References(typeof(TaxRate))] public Guid? TaxRateId { get; set; }
        [References(typeof(SupplierPrice))] public Guid? SupplierPriceId { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
