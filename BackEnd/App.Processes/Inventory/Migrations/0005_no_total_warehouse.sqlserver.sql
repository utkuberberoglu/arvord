/* Inventory: Stock.Total and the Warehouse go (user decision 2026-10-11). The total is Ready + Embedded + Reserved: the
   screens add it up. There was one warehouse (Main): a movement is on the shelf when it is on no production's line, so
   neither StockMovement.WarehouseId nor its "exactly one place" check is needed. A new installation never had them
   (0001): nothing to do. Runs once. */

IF COL_LENGTH('process.Stock', 'Total') IS NOT NULL
BEGIN
    IF OBJECT_ID(N'process.CK_Stock_Total') IS NOT NULL
        ALTER TABLE process.Stock DROP CONSTRAINT CK_Stock_Total;
    ALTER TABLE process.Stock DROP COLUMN Total;
END

IF COL_LENGTH('process.StockMovement', 'WarehouseId') IS NOT NULL
BEGIN
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.StockMovement DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    JOIN sys.foreign_key_columns c ON c.constraint_object_id = fk.object_id
    WHERE fk.parent_object_id = OBJECT_ID(N'process.StockMovement') AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'WarehouseId';
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.StockMovement; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.StockMovement') AND i.is_primary_key = 0
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) = N'WarehouseId');
    IF OBJECT_ID(N'process.CK_StockMovement_Place') IS NOT NULL
        SET @drop += N'ALTER TABLE process.StockMovement DROP CONSTRAINT CK_StockMovement_Place; ';
    EXEC (@drop);
    ALTER TABLE process.StockMovement DROP COLUMN WarehouseId;
END

-- The old warehouse table only (Id, Name, IsActive): the one of 2026-10-12 (it has IsDefault) stays - on a new
-- installation the core has just made that one.
IF OBJECT_ID(N'process.Warehouse') IS NOT NULL AND COL_LENGTH('process.Warehouse', 'IsDefault') IS NULL
    DROP TABLE process.Warehouse;
DELETE FROM process.DataModels WHERE ModelId = '70e19b77-dffb-4e03-b3f5-e249d84d0fb4';   -- Warehouse
