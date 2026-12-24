/* Inventory: repairs (user decision 2026-10-23). The core has just made process.Repair (a product brought in for repair;
   its Id is the repair process's), process.RepairFault (each fault found: part, lot, reason, how many - a repair may have
   many), process.RepairPart (each part taken from the warehouse for it), process.RepairReason (the list of reasons) and
   Item.WarrantyMonths. Here, on every database:
   1. a repair shares the Id of the process it belongs to, as a purchase, a sale and a production do;
   2. a reason's name is unique among the ones not deleted; a fault's and a part's quantity more than zero; a warranty more
      than zero months;
   3. a lot given on a repair, a fault or a part is a lot of that item: (ItemLotId, ItemId) -> ItemLot (Id, ItemId);
   4. a part once per repair per lot - the core makes that key after this file (it leaves out the rows without a lot) -, and
      once with no lot chosen, made here.
   No number changes. Runs once. */

IF OBJECT_ID(N'process.FK_Repair_Request', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Repair ADD CONSTRAINT FK_Repair_Request FOREIGN KEY (Id) REFERENCES dbo.WorkflowInstances (Id)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_RepairReason_ActiveName' AND object_id = OBJECT_ID(N'process.RepairReason'))
    EXEC (N'CREATE UNIQUE INDEX UQ_RepairReason_ActiveName ON process.RepairReason (Name) WHERE IsDeleted = 0');
IF OBJECT_ID(N'process.CK_RepairFault_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.RepairFault ADD CONSTRAINT CK_RepairFault_Quantity CHECK (Quantity > 0)');
IF OBJECT_ID(N'process.CK_RepairPart_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.RepairPart ADD CONSTRAINT CK_RepairPart_Quantity CHECK (Quantity > 0)');
IF OBJECT_ID(N'process.CK_Item_WarrantyMonths', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Item ADD CONSTRAINT CK_Item_WarrantyMonths CHECK (WarrantyMonths IS NULL OR WarrantyMonths > 0)');

IF OBJECT_ID(N'process.FK_Repair_ItemLotOfItem', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Repair ADD CONSTRAINT FK_Repair_ItemLotOfItem
            FOREIGN KEY (ItemLotId, ItemId) REFERENCES process.ItemLot (Id, ItemId)');
IF OBJECT_ID(N'process.FK_RepairFault_ItemLotOfItem', N'F') IS NULL
    EXEC (N'ALTER TABLE process.RepairFault ADD CONSTRAINT FK_RepairFault_ItemLotOfItem
            FOREIGN KEY (ItemLotId, ItemId) REFERENCES process.ItemLot (Id, ItemId)');
IF OBJECT_ID(N'process.FK_RepairPart_ItemLotOfItem', N'F') IS NULL
    EXEC (N'ALTER TABLE process.RepairPart ADD CONSTRAINT FK_RepairPart_ItemLotOfItem
            FOREIGN KEY (ItemLotId, ItemId) REFERENCES process.ItemLot (Id, ItemId)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_RepairPart_NoLot' AND object_id = OBJECT_ID(N'process.RepairPart'))
    EXEC (N'CREATE UNIQUE INDEX UQ_RepairPart_NoLot ON process.RepairPart (RepairId, ItemId) WHERE ItemLotId IS NULL');
