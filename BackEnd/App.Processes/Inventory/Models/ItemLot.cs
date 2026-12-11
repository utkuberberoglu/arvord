using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A lot of an item, or one piece of it with its own serial number - a serial is a lot of one (user decision 2026-10-23).
    /// Only items with <see cref="Item.Tracking"/> Lot or Serial have them. Number: ours, unique across every item, letters
    /// allowed; <see cref="StockBook"/> gives it (the item's prefix and a running number). SupplierNumber: the maker's or the
    /// supplier's number on it. Quantity: how many came into being with it (a serial: 1). ExpiresOn: its last day of use
    /// (null: none), written when it is born (from the item's shelf life, or from its package).
    /// WorkflowStepId: the step it was born in - receiving a purchase, or a production's Done. Everything else is read from
    /// there, not stored: the supplier (the step's process is the Purchase, its CompanyId), when and who (the step's action),
    /// the production a product came out of. Stock is not kept per lot: what is left of a lot is worked out (its quantity,
    /// less what productions were sent of it, <see cref="ProductionItemPart.ItemLotId"/>, and what was delivered,
    /// <see cref="ItemLotDelivery"/>). Migrations/0019 adds (Id, ItemId) as a key so a part's lot must be a lot of that part.
    /// </summary>
    [DataModel("324f5cd9-5814-4ab7-9b6a-bef388cecdc9"), Unique(nameof(Number))]
    public sealed class ItemLot
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [MaxLength(80)] public string Number { get; set; } = "";
        [MaxLength(100)] public string? SupplierNumber { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        public DateTime? ExpiresOn { get; set; }
        [References(typeof(WorkflowStep))] public Guid WorkflowStepId { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
