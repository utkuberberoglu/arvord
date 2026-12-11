/* Inventory: recipes (user decision 2026-10-23). What an item is made of is a recipe (process.ItemRecipe: the item, a name,
   the default one); an item may have several. The component lines belong to a recipe: ItemComponent becomes ItemRecipeLine
   and its ParentItemId goes (the item is the recipe's). A production says which recipe it was sent with
   (ProductionItem.ItemRecipeId) and keeps the list it was sent (process.ProductionItemPart: the recipe's item or an
   alternate, how many); a later change of the recipe does not touch that list. What is set aside for productions is not a
   stored number any more: Stock.Reserved goes, it is the lists of the productions not completed. The core has just made
   the new tables and columns (NULL where rows were already there). Here, on a database that had ItemComponent:
   1. every item with components or productions gets the recipe "Main", its default; the lines and the productions point to it;
   2. the productions not completed get their list from the tree as it is (the same assumption as before); Ready takes back
      what was set aside and gives the lists theirs, so no item's total changes (a part short of its list stops this file);
   3. ParentItemId and Stock.Reserved go, with the rules on them; Stock's rule comes back without Reserved;
   4. the table, its keys and indexes take the name ItemRecipeLine, and process.DataModels follows;
   5. the new columns become NOT NULL (a key or index the core may have made on them goes; it makes them again after this file).
   Then, on every database, the recipes' and the lists' rules (a new installation has them from 0001). Runs once. */

IF COL_LENGTH('process.ItemComponent', 'ParentItemId') IS NOT NULL
BEGIN
    -- 1. recipes
    EXEC (N'INSERT INTO process.ItemRecipe (Id, ItemId, Name, IsDefault, IsDeleted, CreatedAt)
            SELECT NEWID(), x.ItemId, N''Main'', 1, 0, SYSUTCDATETIME()
            FROM (SELECT ParentItemId AS ItemId FROM process.ItemComponent
                  UNION SELECT ItemId FROM process.ProductionItem) x
            WHERE NOT EXISTS (SELECT 1 FROM process.ItemRecipe r WHERE r.ItemId = x.ItemId AND r.IsDeleted = 0)');
    EXEC (N'UPDATE c SET ItemRecipeId = r.Id
            FROM process.ItemComponent c
            JOIN process.ItemRecipe r ON r.ItemId = c.ParentItemId AND r.IsDefault = 1 AND r.IsDeleted = 0
            WHERE c.ItemRecipeId IS NULL');
    EXEC (N'UPDATE p SET ItemRecipeId = r.Id
            FROM process.ProductionItem p
            JOIN process.ItemRecipe r ON r.ItemId = p.ItemId AND r.IsDefault = 1 AND r.IsDeleted = 0
            WHERE p.ItemRecipeId IS NULL');

    -- 2. the lists of the productions not completed: their items x the tree, on the last level
    EXEC (N'WITH Parts AS (
                SELECT p.Id AS ProductionItemId, c.ComponentItemId AS ItemId, CAST(p.Quantity * c.Quantity AS INT) AS Quantity
                FROM process.ProductionItem p
                JOIN dbo.WorkflowInstances i ON i.Id = p.ProductionId AND i.Status <> N''Completed''
                JOIN process.ItemComponent c ON c.ParentItemId = p.ItemId
                UNION ALL
                SELECT x.ProductionItemId, c.ComponentItemId, x.Quantity * c.Quantity
                FROM Parts x
                JOIN process.ItemComponent c ON c.ParentItemId = x.ItemId)
            INSERT INTO process.ProductionItemPart (Id, ProductionItemId, ItemId, Quantity)
            SELECT NEWID(), x.ProductionItemId, x.ItemId, SUM(x.Quantity)
            FROM Parts x
            WHERE NOT EXISTS (SELECT 1 FROM process.ItemComponent c WHERE c.ParentItemId = x.ItemId)
              AND NOT EXISTS (SELECT 1 FROM process.ProductionItemPart l WHERE l.ProductionItemId = x.ProductionItemId)
            GROUP BY x.ProductionItemId, x.ItemId');

    DECLARE @short int;
    EXEC sp_executesql N'SELECT @n = COUNT(*)
        FROM (SELECT l.ItemId, SUM(l.Quantity) AS Listed
              FROM process.ProductionItemPart l
              JOIN process.ProductionItem p ON p.Id = l.ProductionItemId
              JOIN dbo.WorkflowInstances i ON i.Id = p.ProductionId AND i.Status <> N''Completed''
              GROUP BY l.ItemId) x
        LEFT JOIN process.Stock s ON s.ItemId = x.ItemId
             AND s.WarehouseId = (SELECT TOP 1 Id FROM process.Warehouse WHERE IsDefault = 1 AND IsDeleted = 0)
        WHERE ISNULL(s.Ready + s.Reserved, 0) < x.Listed', N'@n int OUTPUT', @n = @short OUTPUT;
    IF @short > 0
        THROW 50001, N'Inventory 0016: what is set aside for the open productions is less than their lists for some parts (the tree changed after they were opened); finish or cancel those productions first.', 1;

    EXEC (N'UPDATE process.Stock SET Ready = Ready + Reserved WHERE Reserved <> 0');
    EXEC (N'UPDATE s SET Ready = s.Ready - x.Listed
            FROM process.Stock s
            JOIN (SELECT l.ItemId, SUM(l.Quantity) AS Listed
                  FROM process.ProductionItemPart l
                  JOIN process.ProductionItem p ON p.Id = l.ProductionItemId
                  JOIN dbo.WorkflowInstances i ON i.Id = p.ProductionId AND i.Status <> N''Completed''
                  GROUP BY l.ItemId) x ON x.ItemId = s.ItemId
            WHERE s.WarehouseId = (SELECT TOP 1 Id FROM process.Warehouse WHERE IsDefault = 1 AND IsDeleted = 0)');

    -- 3. ParentItemId and Stock.Reserved go, with what is on them
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.ItemComponent DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.ItemComponent')
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                  AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'ParentItemId');
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.ItemComponent; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.ItemComponent') AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) = N'ParentItemId');
    IF OBJECT_ID(N'process.CK_ItemComponent_NotItself') IS NOT NULL
        SET @drop += N'ALTER TABLE process.ItemComponent DROP CONSTRAINT CK_ItemComponent_NotItself; ';
    SELECT @drop += N'ALTER TABLE process.Stock DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.Stock') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'Reserved';
    IF OBJECT_ID(N'process.CK_Stock_NotNegative') IS NOT NULL
        SET @drop += N'ALTER TABLE process.Stock DROP CONSTRAINT CK_Stock_NotNegative; ';
    EXEC (@drop);
    EXEC (N'ALTER TABLE process.ItemComponent DROP COLUMN ParentItemId');
    IF COL_LENGTH('process.Stock', 'Reserved') IS NOT NULL
        EXEC (N'ALTER TABLE process.Stock DROP COLUMN Reserved');
    EXEC (N'ALTER TABLE process.Stock ADD CONSTRAINT CK_Stock_NotNegative CHECK (Ready >= 0 AND Embedded >= 0)');

    -- 4. the new name: the table, then every key, check and index that carries the old one
    EXEC sp_rename N'process.ItemComponent', N'ItemRecipeLine';
    DECLARE @rename nvarchar(max) = N'';
    SELECT @rename += N'EXEC sp_rename N''process.' + o.name + N''', N''' + REPLACE(o.name, N'ItemComponent', N'ItemRecipeLine') + N''', N''OBJECT''; '
    FROM sys.objects o
    WHERE o.parent_object_id = OBJECT_ID(N'process.ItemRecipeLine') AND o.name LIKE N'%ItemComponent%';
    SELECT @rename += N'EXEC sp_rename N''process.ItemRecipeLine.' + i.name + N''', N''' + REPLACE(i.name, N'ItemComponent', N'ItemRecipeLine') + N''', N''INDEX''; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.ItemRecipeLine') AND i.name LIKE N'%ItemComponent%'
      AND i.is_primary_key = 0 AND i.is_unique_constraint = 0;
    EXEC (@rename);
    UPDATE process.DataModels SET TableName = N'ItemRecipeLine' WHERE ModelId = 'd51d5da4-0c3c-4f61-be3d-9436fc41028b';
END
GO

-- 5. the new columns NOT NULL (only where the core added them as NULL)
DECLARE @notNull TABLE (TableName sysname, ColumnName sysname);
INSERT INTO @notNull VALUES (N'ItemRecipeLine', N'ItemRecipeId'), (N'ProductionItem', N'ItemRecipeId');
DECLARE @t sysname, @c sysname, @sql nvarchar(max);
DECLARE notNullColumns CURSOR LOCAL FAST_FORWARD FOR
    SELECT n.TableName, n.ColumnName FROM @notNull n
    JOIN sys.columns sc ON sc.object_id = OBJECT_ID(N'process.' + n.TableName) AND sc.name = n.ColumnName AND sc.is_nullable = 1;
OPEN notNullColumns;
FETCH NEXT FROM notNullColumns INTO @t, @c;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'';
    SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(@t) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.' + @t)
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns fc WHERE fc.constraint_object_id = fk.object_id
                  AND COL_NAME(fc.parent_object_id, fc.parent_column_id) = @c);
    SELECT @sql += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.' + QUOTENAME(@t) + N'; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.' + @t) AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) = @c);
    SET @sql += N'ALTER TABLE process.' + QUOTENAME(@t) + N' ALTER COLUMN ' + QUOTENAME(@c) + N' uniqueidentifier NOT NULL;';
    EXEC (@sql);
    FETCH NEXT FROM notNullColumns INTO @t, @c;
END
CLOSE notNullColumns;
DEALLOCATE notNullColumns;
GO

-- the recipes' and the lists' rules (a new installation has them from 0001)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ItemRecipe_ActiveName' AND object_id = OBJECT_ID(N'process.ItemRecipe'))
    EXEC (N'CREATE UNIQUE INDEX UQ_ItemRecipe_ActiveName ON process.ItemRecipe (ItemId, Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ItemRecipe_Default' AND object_id = OBJECT_ID(N'process.ItemRecipe'))
    EXEC (N'CREATE UNIQUE INDEX UQ_ItemRecipe_Default ON process.ItemRecipe (ItemId) WHERE IsDefault = 1 AND IsDeleted = 0');
IF OBJECT_ID(N'process.CK_ItemRecipeLine_Quantity') IS NULL
    EXEC (N'ALTER TABLE process.ItemRecipeLine ADD CONSTRAINT CK_ItemRecipeLine_Quantity CHECK (Quantity > 0)');
IF OBJECT_ID(N'process.CK_ProductionItemPart_Quantity') IS NULL
    EXEC (N'ALTER TABLE process.ProductionItemPart ADD
        CONSTRAINT CK_ProductionItemPart_Quantity CHECK (Quantity > 0),
        CONSTRAINT CK_ProductionItemPart_NotItself CHECK (ReplacesItemId IS NULL OR ReplacesItemId <> ItemId)');
