using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A supplier's price for an item (until 2026-10-26 PurchaseQuote - same model GUID, the table renamed in Migrations/0027:
    /// it is a price, not a quote document); one company may give several for the same item. Quantity: the amount the price
    /// is for (empty: any). Valid until ValidUntil (empty: no end); "still valid" is worked out from it. CurrencyId: its
    /// currency. Who entered it and when is the step that wrote it (WorkflowStepId). Its notes are <see cref="SupplierPriceNote"/>.
    /// The supplier and item's lasting terms (their code, lead time, least order) are <see cref="SupplierItem"/>.
    /// IsDeleted: removed from use (soft delete, as an item or a company is) - it is in no list and no order takes its
    /// price, but the orders made at it keep pointing to it; why it went is its last note.
    /// </summary>
    [DataModel("37904c84-e01b-43b8-81a5-285f45ad221e")]
    public sealed class SupplierPrice
    {
        public Guid Id { get; set; }
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [Precision(18, 4)] public decimal UnitPrice { get; set; }
        [References(typeof(Currency))] public Guid CurrencyId { get; set; }
        [Precision(19, 6)] public decimal? Quantity { get; set; }
        public DateTime? ValidUntil { get; set; }
        [References(typeof(WorkflowStep))] public Guid WorkflowStepId { get; set; }
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
