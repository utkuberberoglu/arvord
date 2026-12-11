/* Inventory: TaxRate's rate is Percentage (0022). A database that ran a build of 2026-10-26 in which the column was still
   called Percent (PERCENT is a T-SQL keyword) got that column too, NOT NULL and empty: it goes, with any rule or default on
   it. Elsewhere there is nothing to do. No number changes. Runs once. */

IF COL_LENGTH('process.TaxRate', 'Percent') IS NOT NULL
BEGIN
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.TaxRate DROP CONSTRAINT ' + QUOTENAME(k.name) + N'; '
    FROM sys.check_constraints k
    WHERE k.parent_object_id = OBJECT_ID(N'process.TaxRate') AND k.definition LIKE N'%[[]Percent]%';
    SELECT @drop += N'ALTER TABLE process.TaxRate DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.TaxRate') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'Percent';
    EXEC (@drop);
    EXEC (N'ALTER TABLE process.TaxRate DROP COLUMN [Percent]');
END
