/* Inventory: brands, models, lots and serial numbers (user decision 2026-10-23). The core has just made process.Brand,
   process.ItemLot (a lot, or one piece with its own serial number: a lot of one), process.ItemLotDelivery and the new
   columns - Item.BrandId, Model, Tracking (None | Lot | Serial; the items already there are None), LotPrefix,
   ShelfLifeDays, and ProductionItemPart.ItemLotId (NULL: no lot chosen; choosing one is not required). Stock does not
   change: it stays per item per warehouse; what is left of a lot is worked out. Here, on every database:
   1. a brand's name is unique among the ones not deleted, and a brand and model is one item among the ones not deleted;
   2. Tracking is None, Lot or Serial; a shelf life is more than zero days; a lot's and a delivery's quantity more than zero;
   3. a production's part may go from several lots, a row each, and once with no lot chosen: the old key (a part once per
      item made) goes - the core makes the one with the lot after this file (it leaves out the rows without a lot), the
      one for the rows without a lot is made here;
   4. a part's lot is a lot of that part: ProductionItemPart (ItemLotId, ItemId) -> ItemLot (Id, ItemId).
   No number changes. Runs once. */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Brand_ActiveName' AND object_id = OBJECT_ID(N'process.Brand'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Brand_ActiveName ON process.Brand (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Item_ActiveBrandModel' AND object_id = OBJECT_ID(N'process.Item'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Item_ActiveBrandModel ON process.Item (BrandId, Model)
            WHERE IsDeleted = 0 AND BrandId IS NOT NULL AND Model IS NOT NULL');

IF OBJECT_ID(N'process.CK_Item_Tracking', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Item ADD CONSTRAINT CK_Item_Tracking CHECK (Tracking IN (N''None'', N''Lot'', N''Serial''))');
IF OBJECT_ID(N'process.CK_Item_ShelfLifeDays', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Item ADD CONSTRAINT CK_Item_ShelfLifeDays CHECK (ShelfLifeDays IS NULL OR ShelfLifeDays > 0)');
IF OBJECT_ID(N'process.CK_ItemLot_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemLot ADD CONSTRAINT CK_ItemLot_Quantity CHECK (Quantity > 0)');
IF OBJECT_ID(N'process.CK_ItemLotDelivery_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemLotDelivery ADD CONSTRAINT CK_ItemLotDelivery_Quantity CHECK (Quantity > 0)');

-- 3. a part from several lots, once without one
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ProductionItemPart_ProductionItemId_ItemId' AND object_id = OBJECT_ID(N'process.ProductionItemPart'))
    DROP INDEX UQ_ProductionItemPart_ProductionItemId_ItemId ON process.ProductionItemPart;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ProductionItemPart_NoLot' AND object_id = OBJECT_ID(N'process.ProductionItemPart'))
    EXEC (N'CREATE UNIQUE INDEX UQ_ProductionItemPart_NoLot ON process.ProductionItemPart (ProductionItemId, ItemId) WHERE ItemLotId IS NULL');

-- 4. a part's lot is a lot of that part
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ItemLot_Id_ItemId' AND object_id = OBJECT_ID(N'process.ItemLot'))
    EXEC (N'CREATE UNIQUE INDEX UQ_ItemLot_Id_ItemId ON process.ItemLot (Id, ItemId)');
IF OBJECT_ID(N'process.FK_ProductionItemPart_ItemLotOfItem', N'F') IS NULL
    EXEC (N'ALTER TABLE process.ProductionItemPart ADD CONSTRAINT FK_ProductionItemPart_ItemLotOfItem
            FOREIGN KEY (ItemLotId, ItemId) REFERENCES process.ItemLot (Id, ItemId)');
