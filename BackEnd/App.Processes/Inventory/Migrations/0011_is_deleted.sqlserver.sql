/* Inventory: the soft-delete flag is IsDeleted, as on every table that has one (user decision 2026-10-12; it was
   IsActive, which also read as the process status "Active"). Item and Company: the core has just added IsDeleted (0 in
   the rows already there, [DefaultValue]); here the removed rows take it (IsDeleted = 1 where IsActive = 0), the old
   column goes with its default, and the "code unique among the rows in use" indexes are made on the new column.
   PurchaseQuote gets IsDeleted for the first time (a quote can be removed from use). The defaults the core gave the new
   columns on tables with rows go too (a new installation has none). A new installation never had IsActive (0001):
   nothing to do. Runs once. */

IF COL_LENGTH('process.Item', 'IsActive') IS NOT NULL
BEGIN
    DROP INDEX IF EXISTS UQ_Item_ActiveCode ON process.Item;
    EXEC (N'UPDATE process.Item SET IsDeleted = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END');
    DECLARE @item nvarchar(max) = N'';
    SELECT @item += N'ALTER TABLE process.Item DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.Item') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'IsActive';
    EXEC (@item);
    ALTER TABLE process.Item DROP COLUMN IsActive;
    EXEC (N'CREATE UNIQUE INDEX UQ_Item_ActiveCode ON process.Item (Code) WHERE IsDeleted = 0');
END

IF COL_LENGTH('process.Company', 'IsActive') IS NOT NULL
BEGIN
    DROP INDEX IF EXISTS UQ_Company_ActiveCode ON process.Company;
    EXEC (N'UPDATE process.Company SET IsDeleted = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END');
    DECLARE @company nvarchar(max) = N'';
    SELECT @company += N'ALTER TABLE process.Company DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.Company') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'IsActive';
    EXEC (@company);
    ALTER TABLE process.Company DROP COLUMN IsActive;
    EXEC (N'CREATE UNIQUE INDEX UQ_Company_ActiveCode ON process.Company (Code) WHERE IsDeleted = 0');
END

DECLARE @defaults nvarchar(max) = N'';
SELECT @defaults += N'ALTER TABLE process.' + QUOTENAME(OBJECT_NAME(d.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
FROM sys.default_constraints d
WHERE d.parent_object_id IN (OBJECT_ID(N'process.Item'), OBJECT_ID(N'process.Company'), OBJECT_ID(N'process.PurchaseQuote'))
  AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'IsDeleted';
EXEC (@defaults);
