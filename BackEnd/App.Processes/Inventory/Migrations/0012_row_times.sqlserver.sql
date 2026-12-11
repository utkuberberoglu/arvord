/* Inventory: the rows' own times (user decision 2026-10-12). Every table whose rows are or may be updated in place has
   UpdatedAt (NULL: never updated): Item, Company, Stock, ItemComponent, SupplierItem, ItemImage, PurchaseQuote and
   ProductionItem - the core has just added it and sets it on every update. Item and Company also say when they were
   added (CreatedAt): nothing else does (a company is saved without a process). The core added CreatedAt as NULL to the
   tables that had rows; here those rows take this migration's moment (when they were really added is not known) and
   the column becomes NOT NULL, as a new installation has it. Runs once. */

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.Item') AND name = N'CreatedAt' AND is_nullable = 1)
BEGIN
    EXEC (N'UPDATE process.Item SET CreatedAt = SYSUTCDATETIME() WHERE CreatedAt IS NULL');
    EXEC (N'ALTER TABLE process.Item ALTER COLUMN CreatedAt DATETIME2(0) NOT NULL');
END

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.Company') AND name = N'CreatedAt' AND is_nullable = 1)
BEGIN
    EXEC (N'UPDATE process.Company SET CreatedAt = SYSUTCDATETIME() WHERE CreatedAt IS NULL');
    EXEC (N'ALTER TABLE process.Company ALTER COLUMN CreatedAt DATETIME2(0) NOT NULL');
END
