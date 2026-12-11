/* Inventory: units of measure and quantities with decimals (user decision 2026-10-23). How an item is counted is a table
   of its own, process.UnitOfMeasure (code, name, how many decimals a quantity may have; the code unique among the units
   not deleted), and every item points to one (Item.UnitOfMeasureId, NOT NULL) instead of the text column Item.Unit. Every
   quantity is in the item's unit and may have decimals: DECIMAL(19,6), not INT (0009 made them whole numbers) -
   Stock.Ready / Embedded, Quantity of ItemRecipeLine, ProductionItem (and its Ready / InProcess), ProductionItemPart,
   PurchaseLine, SaleLine and PurchaseQuote. Prices stay DECIMAL(18,4). The core has just made the table and added the
   column; on a database whose items were already there the column came as NULL. Here
   1. the units' rules: the code unique among the ones not deleted, Decimals 0-6;
   2. the first units, when there are none: pcs, kg, g, m, cm, mm, l, ml;
   3. on a database with Item.Unit: a text no unit has becomes a unit of its own (3 decimals; rename it later), every item
      points to the unit of its text (an empty text: pcs), the column becomes NOT NULL (a key or index the core may already
      have made on it goes; the core makes it again after this file) and Item.Unit goes;
   4. the quantities become DECIMAL(19,6); the checks on their tables and the defaults on them go and come back as they
      were. No number changes (a whole number is the same number with decimals).
   A new installation has the columns as decimals and no Item.Unit already: it gets 1 and 2 only. Runs once. */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_UnitOfMeasure_ActiveCode' AND object_id = OBJECT_ID(N'process.UnitOfMeasure'))
    EXEC (N'CREATE UNIQUE INDEX UQ_UnitOfMeasure_ActiveCode ON process.UnitOfMeasure (Code) WHERE IsDeleted = 0');
IF OBJECT_ID(N'process.CK_UnitOfMeasure_Decimals', N'C') IS NULL
    EXEC (N'ALTER TABLE process.UnitOfMeasure ADD CONSTRAINT CK_UnitOfMeasure_Decimals CHECK (Decimals BETWEEN 0 AND 6)');

-- 2. the first units
EXEC (N'IF NOT EXISTS (SELECT 1 FROM process.UnitOfMeasure)
        INSERT INTO process.UnitOfMeasure (Id, Code, Name, Decimals, IsDeleted, CreatedAt)
        SELECT NEWID(), u.Code, u.Name, u.Decimals, 0, SYSUTCDATETIME()
        FROM (VALUES (N''pcs'', N''Piece'', 0), (N''kg'', N''Kilogram'', 3), (N''g'', N''Gram'', 3), (N''m'', N''Metre'', 3),
                     (N''cm'', N''Centimetre'', 3), (N''mm'', N''Millimetre'', 3), (N''l'', N''Litre'', 3), (N''ml'', N''Millilitre'', 3))
             u (Code, Name, Decimals)');

-- 3. the items' units
IF COL_LENGTH('process.Item', 'Unit') IS NOT NULL
BEGIN
    EXEC (N'INSERT INTO process.UnitOfMeasure (Id, Code, Name, Decimals, IsDeleted, CreatedAt)
            SELECT NEWID(), x.Code, x.Code, 3, 0, SYSUTCDATETIME()
            FROM (SELECT DISTINCT LTRIM(RTRIM(Unit)) AS Code FROM process.Item WHERE LTRIM(RTRIM(Unit)) <> N'''') x
            WHERE NOT EXISTS (SELECT 1 FROM process.UnitOfMeasure u WHERE u.Code = x.Code AND u.IsDeleted = 0)');
    EXEC (N'UPDATE i SET UnitOfMeasureId = u.Id
            FROM process.Item i
            JOIN process.UnitOfMeasure u ON u.IsDeleted = 0
             AND u.Code = CASE WHEN LTRIM(RTRIM(i.Unit)) = N'''' THEN N''pcs'' ELSE LTRIM(RTRIM(i.Unit)) END
            WHERE i.UnitOfMeasureId IS NULL');

    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.Item DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.Item')
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                  AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'UnitOfMeasureId');
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.Item; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.Item') AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) IN (N'UnitOfMeasureId', N'Unit'));
    SELECT @drop += N'ALTER TABLE process.Item DROP CONSTRAINT ' + QUOTENAME(dc.name) + N'; '
    FROM sys.default_constraints dc
    WHERE dc.parent_object_id = OBJECT_ID(N'process.Item') AND COL_NAME(dc.parent_object_id, dc.parent_column_id) = N'Unit';
    EXEC (@drop);

    EXEC (N'ALTER TABLE process.Item ALTER COLUMN UnitOfMeasureId uniqueidentifier NOT NULL');
    EXEC (N'ALTER TABLE process.Item DROP COLUMN Unit');
END

-- 4. the quantities: DECIMAL(19,6)
DECLARE @columns TABLE (TableName sysname, ColumnName sysname, Nullable bit);
INSERT INTO @columns VALUES
    (N'Stock', N'Ready', 0), (N'Stock', N'Embedded', 0), (N'ItemRecipeLine', N'Quantity', 0),
    (N'ProductionItem', N'Quantity', 0), (N'ProductionItem', N'Ready', 0), (N'ProductionItem', N'InProcess', 0),
    (N'ProductionItemPart', N'Quantity', 0), (N'PurchaseLine', N'Quantity', 0), (N'SaleLine', N'Quantity', 0),
    (N'PurchaseQuote', N'Quantity', 1);
DELETE c FROM @columns c
WHERE NOT EXISTS (SELECT 1 FROM sys.columns x JOIN sys.types t ON t.user_type_id = x.user_type_id
                  WHERE x.object_id = OBJECT_ID(N'process.' + c.TableName) AND x.name = c.ColumnName AND t.name = N'int');

IF EXISTS (SELECT 1 FROM @columns)
BEGIN
    DECLARE @rules TABLE (TableName sysname, Name sysname, Kind char(1), ColumnName sysname NULL, Definition nvarchar(max));
    INSERT INTO @rules
    SELECT OBJECT_NAME(k.parent_object_id), k.name, 'C', NULL, k.definition
    FROM sys.check_constraints k
    WHERE k.parent_object_id IN (SELECT OBJECT_ID(N'process.' + TableName) FROM @columns);
    INSERT INTO @rules
    SELECT OBJECT_NAME(d.parent_object_id), d.name, 'D', COL_NAME(d.parent_object_id, d.parent_column_id), d.definition
    FROM sys.default_constraints d
    JOIN @columns c ON d.parent_object_id = OBJECT_ID(N'process.' + c.TableName)
                   AND COL_NAME(d.parent_object_id, d.parent_column_id) = c.ColumnName;

    DECLARE @sql nvarchar(max) = N'';
    SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(TableName) + N' DROP CONSTRAINT ' + QUOTENAME(Name) + N'; ' FROM @rules;
    EXEC (@sql);

    SET @sql = N'';
    SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(TableName) + N' ALTER COLUMN ' + QUOTENAME(ColumnName)
                 + N' DECIMAL(19,6) ' + CASE Nullable WHEN 1 THEN N'NULL' ELSE N'NOT NULL' END + N'; '
    FROM @columns;
    EXEC (@sql);

    SET @sql = N'';
    SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(TableName) + N' ADD CONSTRAINT ' + QUOTENAME(Name)
                 + CASE Kind WHEN 'C' THEN N' CHECK ' + Definition
                             ELSE N' DEFAULT ' + Definition + N' FOR ' + QUOTENAME(ColumnName) END + N'; '
    FROM @rules;
    EXEC (@sql);
END
