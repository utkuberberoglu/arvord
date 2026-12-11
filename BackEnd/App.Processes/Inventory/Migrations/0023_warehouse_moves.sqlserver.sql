/* Inventory: addresses and stock transfers (user decision 2026-10-26). There is one warehouse table; purchases, sales and
   productions carry no warehouse column. The core has just made process.Address (a postal address, in one table, that a
   warehouse - and later others - points to: Warehouse.AddressId), process.StockTransfer (goods moved from one warehouse to
   another; its Id is the transfer process's) and process.StockTransferLine (what it moved). Here, on every database:
   1. a transfer shares the Id of the process it belongs to, as a purchase or a sale does, and goes from one warehouse to
      another, not the same;
   2. a line's quantity is more than zero; an item and lot once per transfer - the core makes that key after this file (it
      leaves out the rows without a lot) -, and once with no lot chosen, made here;
   3. a line's lot is a lot of that item: (ItemLotId, ItemId) -> ItemLot (Id, ItemId).
   No number changes. Runs once. */

IF OBJECT_ID(N'process.FK_StockTransfer_Request', N'F') IS NULL
    EXEC (N'ALTER TABLE process.StockTransfer ADD CONSTRAINT FK_StockTransfer_Request FOREIGN KEY (Id) REFERENCES dbo.WorkflowInstances (Id)');
IF OBJECT_ID(N'process.CK_StockTransfer_Warehouses', N'C') IS NULL
    EXEC (N'ALTER TABLE process.StockTransfer ADD CONSTRAINT CK_StockTransfer_Warehouses CHECK (FromWarehouseId <> ToWarehouseId)');

IF OBJECT_ID(N'process.CK_StockTransferLine_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.StockTransferLine ADD CONSTRAINT CK_StockTransferLine_Quantity CHECK (Quantity > 0)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_StockTransferLine_NoLot' AND object_id = OBJECT_ID(N'process.StockTransferLine'))
    EXEC (N'CREATE UNIQUE INDEX UQ_StockTransferLine_NoLot ON process.StockTransferLine (StockTransferId, ItemId) WHERE ItemLotId IS NULL');
IF OBJECT_ID(N'process.FK_StockTransferLine_ItemLotOfItem', N'F') IS NULL
    EXEC (N'ALTER TABLE process.StockTransferLine ADD CONSTRAINT FK_StockTransferLine_ItemLotOfItem
            FOREIGN KEY (ItemLotId, ItemId) REFERENCES process.ItemLot (Id, ItemId)');
