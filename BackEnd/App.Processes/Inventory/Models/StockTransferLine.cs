using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An item a stock transfer moved and how many (user decision 2026-10-26, Migrations/0023), in the item's unit; its lot
    /// when one was chosen (null: not chosen; it must be a lot of this item). Written only by <see cref="StockBook.Transfer"/>;
    /// the same item and lot again adds to its row.
    /// </summary>
    [DataModel("db162351-9318-4e0d-8793-b302c2099d8d"), Unique(nameof(StockTransferId), nameof(ItemId), nameof(ItemLotId))]
    public sealed class StockTransferLine
    {
        public Guid Id { get; set; }
        [References(typeof(StockTransfer))] public Guid StockTransferId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(ItemLot))] public Guid? ItemLotId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
