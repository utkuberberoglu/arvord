/* Inventory: production logs (user decision 2026-10-26). Who made how many of a production's item, from when to when, is
   process.ProductionLog (one row a run; EndedAt NULL = still running; good and scrap apart; the target of that day kept on
   the row); performance, quality and how many were made are worked out from its rows. The core has just made the table.
   Here, on every database:
   1. a run ends after it starts; its quantities are not negative; its target is more than zero (NULL: none);
   2. ProductionItem.Ready and InProcess go (added 2026-10-11 in 0010, never written): the logs' totals and the open log say
      them now - their rule and any default on them go first. A new installation never had them.
   No number changes. Runs once. */

IF OBJECT_ID(N'process.CK_ProductionLog_Ended', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ProductionLog ADD CONSTRAINT CK_ProductionLog_Ended CHECK (EndedAt IS NULL OR EndedAt > StartedAt)');
IF OBJECT_ID(N'process.CK_ProductionLog_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ProductionLog ADD CONSTRAINT CK_ProductionLog_Quantity CHECK (Quantity >= 0 AND ScrapQuantity >= 0)');
IF OBJECT_ID(N'process.CK_ProductionLog_StandardSeconds', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ProductionLog ADD CONSTRAINT CK_ProductionLog_StandardSeconds CHECK (StandardSeconds IS NULL OR StandardSeconds > 0)');

IF COL_LENGTH('process.ProductionItem', 'Ready') IS NOT NULL OR COL_LENGTH('process.ProductionItem', 'InProcess') IS NOT NULL
BEGIN
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.ProductionItem DROP CONSTRAINT ' + QUOTENAME(k.name) + N'; '
    FROM sys.check_constraints k
    WHERE k.parent_object_id = OBJECT_ID(N'process.ProductionItem')
      AND (k.definition LIKE N'%[[]Ready]%' OR k.definition LIKE N'%[[]InProcess]%');
    SELECT @drop += N'ALTER TABLE process.ProductionItem DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.ProductionItem')
      AND COL_NAME(d.parent_object_id, d.parent_column_id) IN (N'Ready', N'InProcess');
    EXEC (@drop);

    IF COL_LENGTH('process.ProductionItem', 'Ready') IS NOT NULL
        EXEC (N'ALTER TABLE process.ProductionItem DROP COLUMN Ready');
    IF COL_LENGTH('process.ProductionItem', 'InProcess') IS NOT NULL
        EXEC (N'ALTER TABLE process.ProductionItem DROP COLUMN InProcess');
END
