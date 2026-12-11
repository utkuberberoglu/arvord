using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// Goods moved from one warehouse to another (user decision 2026-10-26, Migrations/0023): its Id is the transfer process's,
    /// as a purchase's or a sale's is - so when, who and its state are the process's own record. One way: from FromWarehouseId
    /// to ToWarehouseId (not the same). What was moved is its lines (<see cref="StockTransferLine"/>), written with the stock
    /// by <see cref="StockBook.Transfer"/>.
    /// </summary>
    [DataModel("03ec28c6-b224-441a-a122-dba1dfea480f")]
    public sealed class StockTransfer
    {
        public Guid Id { get; set; }
        [References(typeof(Warehouse))] public Guid FromWarehouseId { get; set; }
        [References(typeof(Warehouse))] public Guid ToWarehouseId { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
