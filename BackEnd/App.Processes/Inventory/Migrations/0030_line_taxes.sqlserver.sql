/* Inventory: a line's tax is one of the company's own taxes (owner's decision 2026-11-25). The company defines its taxes
   itself (process.TaxRate: a name it types and a rate) and a purchase's or a sale's line points to one (TaxRateId, NULL = no
   tax) instead of keeping a percentage of its own: the rate is kept on the tax only. A tax a line uses never changes (a
   different name or rate is a new tax), so an old document reads as it was issued. The core has just added
   PurchaseLine.TaxRateId and SaleLine.TaxRateId (UNIQUEIDENTIFIER NULL); it makes their keys FK_PurchaseLine_TaxRateId and
   FK_SaleLine_TaxRateId (-> TaxRate) and their indexes just after this file. Here, on every database:
   1. a tax's rate takes up to four decimals: TaxRate.Percentage DECIMAL(5,2) -> DECIMAL(7,4) NOT NULL, still 0-100
      (CK_TaxRate_Percent is made again around the change);
   2. each line's TaxPercent becomes its link: the tax in use with exactly that rate when there is exactly one; otherwise a
      tax named "Tax N%" made for that rate, already taken out of use (IsDeleted = 1: it is in nobody's list, and the line
      keeps it); a line without a percentage, or with 0 when no tax in use has 0, has no tax;
   3. TaxPercent goes from PurchaseLine and SaleLine, with every rule, default and index on it; CK_PurchaseLine_Terms and
      CK_SaleLine_Terms are made again without it (a discount 0-100; a sale line's cost not negative).
   A database made after this never had TaxPercent (0027 left its rules out there): then only the two rules are made.
   Runs once.
   Customer data impact: every purchase and sale line that had a tax percentage keeps its tax amount - it now points to a
   tax of that same rate (the company's one in use with that rate when there is exactly one; else a new tax "Tax N%", taken
   out of use, which only those lines keep); TaxPercent goes. Totals and reports are unchanged. A line with no percentage,
   or 0% where the company has no 0% tax, has no tax. */

DECLARE @drop nvarchar(max);

-- 1. a rate with up to four decimals
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.TaxRate') AND name = N'Percentage' AND (precision <> 7 OR scale <> 4))
BEGIN
    SET @drop = N'';
    SELECT @drop += N'ALTER TABLE process.TaxRate DROP CONSTRAINT ' + QUOTENAME(k.name) + N'; '
    FROM sys.check_constraints k
    WHERE k.parent_object_id = OBJECT_ID(N'process.TaxRate') AND k.definition LIKE N'%[[]Percentage]%';
    SELECT @drop += N'ALTER TABLE process.TaxRate DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.TaxRate') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'Percentage';
    SET @drop += N'ALTER TABLE process.TaxRate ALTER COLUMN Percentage decimal(7,4) NOT NULL;';
    EXEC (@drop);
END
IF OBJECT_ID(N'process.CK_TaxRate_Percent', N'C') IS NULL
    EXEC (N'ALTER TABLE process.TaxRate ADD CONSTRAINT CK_TaxRate_Percent CHECK (Percentage >= 0 AND Percentage <= 100)');

-- 2. a line's percentage becomes its tax (#lineTaxes: each rate the lines have, and the tax it becomes)
IF OBJECT_ID(N'tempdb..#lineTaxes') IS NOT NULL
    DROP TABLE #lineTaxes;
CREATE TABLE #lineTaxes (Percentage decimal(5,2) NOT NULL PRIMARY KEY, TaxRateId uniqueidentifier NULL);
IF COL_LENGTH('process.PurchaseLine', 'TaxPercent') IS NOT NULL
    EXEC (N'INSERT INTO #lineTaxes (Percentage)
            SELECT DISTINCT l.TaxPercent FROM process.PurchaseLine l
            WHERE l.TaxPercent IS NOT NULL AND NOT EXISTS (SELECT 1 FROM #lineTaxes r WHERE r.Percentage = l.TaxPercent)');
IF COL_LENGTH('process.SaleLine', 'TaxPercent') IS NOT NULL
    EXEC (N'INSERT INTO #lineTaxes (Percentage)
            SELECT DISTINCT l.TaxPercent FROM process.SaleLine l
            WHERE l.TaxPercent IS NOT NULL AND NOT EXISTS (SELECT 1 FROM #lineTaxes r WHERE r.Percentage = l.TaxPercent)');

-- the one tax in use with exactly that rate
UPDATE r SET TaxRateId = t.Id
FROM #lineTaxes r
JOIN process.TaxRate t ON t.IsDeleted = 0 AND t.Percentage = r.Percentage
WHERE (SELECT COUNT(*) FROM process.TaxRate o WHERE o.IsDeleted = 0 AND o.Percentage = r.Percentage) = 1;

-- else a tax made for it, out of use - but 0 with no tax in use at 0 is no tax
UPDATE #lineTaxes SET TaxRateId = NEWID()
WHERE TaxRateId IS NULL
  AND (Percentage <> 0 OR EXISTS (SELECT 1 FROM process.TaxRate t WHERE t.IsDeleted = 0 AND t.Percentage = 0));
INSERT INTO process.TaxRate (Id, Name, Percentage, IsDeleted, CreatedAt)
SELECT r.TaxRateId,
       N'Tax ' + CASE WHEN r.Percentage = ROUND(r.Percentage, 0) THEN CONVERT(nvarchar(10), CONVERT(int, r.Percentage))
                      WHEN r.Percentage = ROUND(r.Percentage, 1) THEN CONVERT(nvarchar(10), CONVERT(decimal(4,1), r.Percentage))
                      ELSE CONVERT(nvarchar(10), r.Percentage) END + N'%',
       r.Percentage, 1, SYSUTCDATETIME()
FROM #lineTaxes r
WHERE r.TaxRateId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM process.TaxRate t WHERE t.Id = r.TaxRateId);

IF COL_LENGTH('process.PurchaseLine', 'TaxPercent') IS NOT NULL
    EXEC (N'UPDATE l SET TaxRateId = r.TaxRateId
            FROM process.PurchaseLine l JOIN #lineTaxes r ON r.Percentage = l.TaxPercent
            WHERE l.TaxRateId IS NULL AND r.TaxRateId IS NOT NULL');
IF COL_LENGTH('process.SaleLine', 'TaxPercent') IS NOT NULL
    EXEC (N'UPDATE l SET TaxRateId = r.TaxRateId
            FROM process.SaleLine l JOIN #lineTaxes r ON r.Percentage = l.TaxPercent
            WHERE l.TaxRateId IS NULL AND r.TaxRateId IS NOT NULL');
DROP TABLE #lineTaxes;

-- 3. TaxPercent goes, with its rules, defaults and indexes; the lines' rules are made again without it
DECLARE @table sysname;
DECLARE lineTables CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.TableName FROM (VALUES (N'PurchaseLine'), (N'SaleLine')) t (TableName)
    WHERE COL_LENGTH(N'process.' + t.TableName, 'TaxPercent') IS NOT NULL;
OPEN lineTables;
FETCH NEXT FROM lineTables INTO @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @drop = N'';
    SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(k.name) + N'; '
    FROM sys.check_constraints k
    WHERE k.parent_object_id = OBJECT_ID(N'process.' + @table) AND k.definition LIKE N'%[[]TaxPercent]%';
    SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.' + @table) AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'TaxPercent';
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.' + QUOTENAME(@table) + N'; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.' + @table) AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) = N'TaxPercent');
    SET @drop += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP COLUMN TaxPercent;';
    EXEC (@drop);
    FETCH NEXT FROM lineTables INTO @table;
END
CLOSE lineTables;
DEALLOCATE lineTables;

IF OBJECT_ID(N'process.CK_PurchaseLine_Terms', N'C') IS NULL
    EXEC (N'ALTER TABLE process.PurchaseLine ADD CONSTRAINT CK_PurchaseLine_Terms
            CHECK (DiscountPercent IS NULL OR DiscountPercent BETWEEN 0 AND 100)');
IF OBJECT_ID(N'process.CK_SaleLine_Terms', N'C') IS NULL
    EXEC (N'ALTER TABLE process.SaleLine ADD CONSTRAINT CK_SaleLine_Terms
            CHECK ((DiscountPercent IS NULL OR DiscountPercent BETWEEN 0 AND 100) AND (UnitCost IS NULL OR UnitCost >= 0))');
