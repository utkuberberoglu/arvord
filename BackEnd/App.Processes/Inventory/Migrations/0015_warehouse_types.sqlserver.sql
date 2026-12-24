/* Inventory: warehouse types (user decision 2026-10-23). What a warehouse is - main, production, finished goods... - is a
   table of its own, process.WarehouseType (the name unique among the types not deleted), and every warehouse points to
   one (Warehouse.WarehouseTypeId, NOT NULL); a type may have many warehouses. The core has just made the table and added
   the column; on a database whose warehouses were already there the column came as NULL. Here
   1. the types' rule: the name unique among the ones not deleted (a new installation has it from 0001);
   2. the warehouses without a type take the type Main, made when there is none;
   3. the column becomes NOT NULL, as a new installation has it (a key or index the core may already have made on it
      stops the change: it goes here and the core makes it again after this file).
   No warehouse's name, default or number changes. A new installation has all of it already (0001, 0013): nothing to do.
   Runs once. */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_WarehouseType_ActiveName' AND object_id = OBJECT_ID(N'process.WarehouseType'))
    EXEC (N'CREATE UNIQUE INDEX UQ_WarehouseType_ActiveName ON process.WarehouseType (Name) WHERE IsDeleted = 0');

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.Warehouse') AND name = N'WarehouseTypeId' AND is_nullable = 1)
BEGIN
    EXEC (N'IF EXISTS (SELECT 1 FROM process.Warehouse WHERE WarehouseTypeId IS NULL)
              AND NOT EXISTS (SELECT 1 FROM process.WarehouseType WHERE Name = N''Main'' AND IsDeleted = 0)
            INSERT INTO process.WarehouseType (Id, Name, IsDeleted, CreatedAt) VALUES (NEWID(), N''Main'', 0, SYSUTCDATETIME())');
    EXEC (N'UPDATE process.Warehouse
            SET WarehouseTypeId = (SELECT TOP 1 Id FROM process.WarehouseType WHERE Name = N''Main'' AND IsDeleted = 0)
            WHERE WarehouseTypeId IS NULL');

    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.Warehouse DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.Warehouse')
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                  AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'WarehouseTypeId');
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.Warehouse; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.Warehouse') AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) = N'WarehouseTypeId');
    EXEC (@drop);

    EXEC (N'ALTER TABLE process.Warehouse ALTER COLUMN WarehouseTypeId uniqueidentifier NOT NULL');
END
