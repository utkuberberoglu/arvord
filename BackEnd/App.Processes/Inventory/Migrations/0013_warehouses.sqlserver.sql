/* Inventory: warehouses (user decision 2026-10-12). An item's numbers are kept per warehouse: Stock is one row per item
   per warehouse (it was one row per item, its Id the item's). The core has just made process.Warehouse and added
   Stock.ItemId and Stock.WarehouseId (NULL in the rows already there); here
   1. the default warehouse is made ("Main") when there is none - on every database, a new installation too: a stock
      change uses it when no warehouse is chosen, so with it alone the package works as with a single warehouse;
   2. the key that tied a row's Id to its item goes: a row has its own Id now (also where Stock has no row yet -
      there the core added the two columns NOT NULL and step 3 has nothing to do);
   3. the rows already there take their item (their own Id until now) and the default warehouse, and the two columns
      become NOT NULL as a new installation has them;
   4. the warehouses' rules: the name unique among the ones not deleted, one default (a new installation has them
      from 0001).
   No number changes. Runs once.
   Since 2026-10-23 every warehouse has a type (process.WarehouseType, migration 0015): where this file still runs, the
   core has made both tables from today's models, so the default warehouse is made with the type Main (made here too).
   A database that ran this file before then gets the type from 0015. */

IF NOT EXISTS (SELECT 1 FROM process.Warehouse WHERE IsDefault = 1 AND IsDeleted = 0)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM process.WarehouseType WHERE Name = N'Main' AND IsDeleted = 0)
        INSERT INTO process.WarehouseType (Id, Name, IsDeleted, CreatedAt) VALUES (NEWID(), N'Main', 0, SYSUTCDATETIME());
    INSERT INTO process.Warehouse (Id, Name, WarehouseTypeId, IsDefault, IsDeleted, CreatedAt)
    SELECT NEWID(), N'Main', t.Id, 1, 0, SYSUTCDATETIME()
    FROM process.WarehouseType t WHERE t.Name = N'Main' AND t.IsDeleted = 0;
END

IF OBJECT_ID(N'process.FK_Stock_Item') IS NOT NULL
    ALTER TABLE process.Stock DROP CONSTRAINT FK_Stock_Item;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.Stock') AND name IN (N'ItemId', N'WarehouseId') AND is_nullable = 1)
BEGIN
    EXEC (N'UPDATE process.Stock SET ItemId = Id WHERE ItemId IS NULL');
    EXEC (N'UPDATE process.Stock SET WarehouseId = (SELECT TOP 1 Id FROM process.Warehouse WHERE IsDefault = 1 AND IsDeleted = 0) WHERE WarehouseId IS NULL');

    -- Keys and indexes the core may already have made on the two columns stop them changing; it makes them again after this file.
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.Stock DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.Stock')
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                  AND COL_NAME(c.parent_object_id, c.parent_column_id) IN (N'ItemId', N'WarehouseId'));
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.Stock; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.Stock') AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) IN (N'ItemId', N'WarehouseId'));
    EXEC (@drop);

    EXEC (N'ALTER TABLE process.Stock ALTER COLUMN ItemId uniqueidentifier NOT NULL');
    EXEC (N'ALTER TABLE process.Stock ALTER COLUMN WarehouseId uniqueidentifier NOT NULL');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Warehouse_ActiveName' AND object_id = OBJECT_ID(N'process.Warehouse'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Warehouse_ActiveName ON process.Warehouse (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Warehouse_Default' AND object_id = OBJECT_ID(N'process.Warehouse'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Warehouse_Default ON process.Warehouse (IsDefault) WHERE IsDefault = 1 AND IsDeleted = 0');
