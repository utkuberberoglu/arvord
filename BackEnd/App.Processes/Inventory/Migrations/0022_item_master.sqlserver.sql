/* Inventory: the item card's master data (user decision 2026-10-26). The core has just made process.ItemUnitConversion
   (an item's other units: 1 box = 12 pcs; quantities stay in the item's own unit), process.ItemBarcode, process.TaxRate,
   process.PriceList + process.ItemPrice (sale prices; purchase prices stay the suppliers' quotes), process.ItemReorderLevel
   (per item per warehouse) and the columns Item.TaxRateId, WeightKg, LengthMm, WidthMm, HeightMm and
   SupplierItem.LeadTimeDays, MinOrderQuantity. The item's images become its files: ItemImage is ItemFile now (same model),
   with Kind (Image | Document) - the core has just added it, Image in the rows already there. Here:
   1. on a database with ItemImage: the table, its keys and indexes take the name ItemFile, and process.DataModels follows;
   2. the defaults the core gave Kind and Item.Tracking (0019) on tables with rows go - a new installation has none, and the
      code always writes them;
   3. a file is an Image or a Document; a factor, a lead time, a least order and the sizes more than zero; a tax rate 0-100;
      a price 0 or more; a reorder level 0 or more and its quantity more than zero; a tax rate's and a price list's name
      unique among the ones not deleted;
   4. a barcode's unit is one of the item's other units: (ItemId, UnitOfMeasureId) -> ItemUnitConversion - that unique key
      is made here (the core would make it only after this file).
   No number changes. Runs once. */

-- 1. ItemImage -> ItemFile
IF OBJECT_ID(N'process.ItemImage', N'U') IS NOT NULL
BEGIN
    EXEC sp_rename N'process.ItemImage', N'ItemFile';
    DECLARE @rename nvarchar(max) = N'';
    SELECT @rename += N'EXEC sp_rename N''process.' + o.name + N''', N''' + REPLACE(o.name, N'ItemImage', N'ItemFile') + N''', N''OBJECT''; '
    FROM sys.objects o
    WHERE o.parent_object_id = OBJECT_ID(N'process.ItemFile') AND o.name LIKE N'%ItemImage%';
    SELECT @rename += N'EXEC sp_rename N''process.ItemFile.' + i.name + N''', N''' + REPLACE(i.name, N'ItemImage', N'ItemFile') + N''', N''INDEX''; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.ItemFile') AND i.name LIKE N'%ItemImage%'
      AND i.is_primary_key = 0 AND i.is_unique_constraint = 0;
    EXEC (@rename);
    UPDATE process.DataModels SET TableName = N'ItemFile' WHERE ModelId = '5b8e2f0a-7c41-4d6e-9a3b-2e1f8c7d6a59';
END

-- 2. the core's defaults on tables with rows
IF OBJECT_ID(N'process.DF_ItemFile_Kind', N'D') IS NOT NULL
    ALTER TABLE process.ItemFile DROP CONSTRAINT DF_ItemFile_Kind;
IF OBJECT_ID(N'process.DF_Item_Tracking', N'D') IS NOT NULL
    ALTER TABLE process.Item DROP CONSTRAINT DF_Item_Tracking;

-- 3. rules
IF OBJECT_ID(N'process.CK_ItemFile_Kind', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemFile ADD CONSTRAINT CK_ItemFile_Kind CHECK (Kind IN (N''Image'', N''Document''))');
IF OBJECT_ID(N'process.CK_ItemUnitConversion_Factor', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemUnitConversion ADD CONSTRAINT CK_ItemUnitConversion_Factor CHECK (Factor > 0)');
IF OBJECT_ID(N'process.CK_TaxRate_Percent', N'C') IS NULL
    EXEC (N'ALTER TABLE process.TaxRate ADD CONSTRAINT CK_TaxRate_Percent CHECK (Percentage >= 0 AND Percentage <= 100)');
IF OBJECT_ID(N'process.CK_ItemPrice_UnitPrice', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemPrice ADD CONSTRAINT CK_ItemPrice_UnitPrice CHECK (UnitPrice >= 0)');
IF OBJECT_ID(N'process.CK_ItemReorderLevel_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemReorderLevel ADD CONSTRAINT CK_ItemReorderLevel_Quantity
            CHECK (ReorderLevel >= 0 AND (ReorderQuantity IS NULL OR ReorderQuantity > 0))');
IF OBJECT_ID(N'process.CK_SupplierItem_Terms', N'C') IS NULL
    EXEC (N'ALTER TABLE process.SupplierItem ADD CONSTRAINT CK_SupplierItem_Terms
            CHECK ((LeadTimeDays IS NULL OR LeadTimeDays > 0) AND (MinOrderQuantity IS NULL OR MinOrderQuantity > 0))');
IF OBJECT_ID(N'process.CK_Item_Size', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Item ADD CONSTRAINT CK_Item_Size
            CHECK ((WeightKg IS NULL OR WeightKg > 0) AND (LengthMm IS NULL OR LengthMm > 0)
               AND (WidthMm IS NULL OR WidthMm > 0) AND (HeightMm IS NULL OR HeightMm > 0))');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_TaxRate_ActiveName' AND object_id = OBJECT_ID(N'process.TaxRate'))
    EXEC (N'CREATE UNIQUE INDEX UQ_TaxRate_ActiveName ON process.TaxRate (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_PriceList_ActiveName' AND object_id = OBJECT_ID(N'process.PriceList'))
    EXEC (N'CREATE UNIQUE INDEX UQ_PriceList_ActiveName ON process.PriceList (Name) WHERE IsDeleted = 0');

-- 4. a barcode's unit is one of its item's units
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ItemUnitConversion_ItemId_UnitOfMeasureId' AND object_id = OBJECT_ID(N'process.ItemUnitConversion'))
    EXEC (N'CREATE UNIQUE INDEX UQ_ItemUnitConversion_ItemId_UnitOfMeasureId ON process.ItemUnitConversion (ItemId, UnitOfMeasureId)');
IF OBJECT_ID(N'process.FK_ItemBarcode_UnitOfItem', N'F') IS NULL
    EXEC (N'ALTER TABLE process.ItemBarcode ADD CONSTRAINT FK_ItemBarcode_UnitOfItem
            FOREIGN KEY (ItemId, UnitOfMeasureId) REFERENCES process.ItemUnitConversion (ItemId, UnitOfMeasureId)');
