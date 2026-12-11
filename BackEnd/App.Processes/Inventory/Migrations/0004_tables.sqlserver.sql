/* Inventory: the tables by their own names (user decision 2026-10-11). Purchases and sales are two tables each (the old
   Order and OrderLine held both, with a Kind); a production makes its items (ProductionItem) instead of one ItemId and
   Quantity; the stock numbers are "Stock". The core has just added Sale, SaleLine, ProductionItem and the new columns
   (StockMovement.ProductionId, PurchaseLineId, SaleLineId; PurchaseLine.PurchaseId) on the old tables; here the rows move
   over (a sale keeps its Id, so its movements keep pointing at it), the old columns go, and every table, key and index takes
   its new name - process.DataModels follows, so the core finds them. A new installation made the new names already
   (0001): nothing to do. Runs once. */

IF OBJECT_ID('process.Inventory_Item') IS NOT NULL
BEGIN
    -- 1. sales out of the old Order / OrderLine, with their Ids; movements point at the right line
    EXEC (N'INSERT INTO process.Sale (Id, CompanyId, Currency)
            SELECT Id, CompanyId, Currency FROM process.Inventory_Order WHERE Kind = N''Sale''');
    EXEC (N'INSERT INTO process.SaleLine (Id, SaleId, ItemId, Quantity, UnitPrice)
            SELECT l.Id, l.OrderId, l.ItemId, l.Quantity, l.UnitPrice
            FROM process.Inventory_OrderLine l JOIN process.Inventory_Order o ON o.Id = l.OrderId WHERE o.Kind = N''Sale''');
    EXEC (N'UPDATE process.Inventory_StockMovement SET SaleLineId = OrderLineId WHERE OrderLineId IN (SELECT Id FROM process.SaleLine)');
    EXEC (N'UPDATE process.Inventory_StockMovement SET PurchaseLineId = OrderLineId WHERE OrderLineId IS NOT NULL AND SaleLineId IS NULL');
    EXEC (N'UPDATE process.Inventory_OrderLine SET PurchaseId = OrderId');

    -- 2. a production's item and quantity become its first ProductionItem; movements on its line
    EXEC (N'INSERT INTO process.ProductionItem (Id, ProductionId, ItemId, Quantity)
            SELECT NEWID(), Id, ItemId, Quantity FROM process.Inventory_ProductionOrder');
    EXEC (N'UPDATE process.Inventory_StockMovement SET ProductionId = ProductionOrderId');

    -- 3. the keys, checks, defaults and indexes on the columns that go (the core keys and indexes every reference)
    DECLARE @gone TABLE (TableName sysname, ColumnName sysname);
    INSERT INTO @gone VALUES
        (N'Inventory_StockMovement', N'OrderLineId'), (N'Inventory_StockMovement', N'ProductionOrderId'),
        (N'Inventory_OrderLine', N'OrderId'), (N'Inventory_Order', N'Kind'),
        (N'Inventory_ProductionOrder', N'ItemId'), (N'Inventory_ProductionOrder', N'Quantity');
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE EXISTS (SELECT 1 FROM sys.foreign_key_columns c JOIN @gone g
                  ON c.parent_object_id = OBJECT_ID(N'process.' + g.TableName) AND COL_NAME(c.parent_object_id, c.parent_column_id) = g.ColumnName
                  WHERE c.constraint_object_id = fk.object_id);
    SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(OBJECT_NAME(parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(name) + N'; '
    FROM sys.check_constraints
    WHERE name IN (N'CK_Inventory_Order_Kind', N'CK_Inventory_ProductionOrder_Quantity', N'CK_Inventory_StockMovement_Place');
    SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(OBJECT_NAME(d.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d JOIN @gone g
      ON d.parent_object_id = OBJECT_ID(N'process.' + g.TableName) AND COL_NAME(d.parent_object_id, d.parent_column_id) = g.ColumnName;
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.' + QUOTENAME(OBJECT_NAME(i.object_id)) + N'; '
    FROM sys.indexes i
    WHERE i.is_primary_key = 0 AND i.is_unique_constraint = 0
      AND EXISTS (SELECT 1 FROM sys.index_columns ic JOIN @gone g
                  ON ic.object_id = OBJECT_ID(N'process.' + g.TableName) AND COL_NAME(ic.object_id, ic.column_id) = g.ColumnName
                  WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id);
    EXEC (@drop);

    -- 4. the old columns go; the sales leave the purchase tables
    EXEC (N'ALTER TABLE process.Inventory_StockMovement DROP COLUMN OrderLineId, ProductionOrderId');
    EXEC (N'DELETE FROM process.Inventory_OrderLine WHERE Id IN (SELECT Id FROM process.SaleLine)');
    EXEC (N'DELETE FROM process.Inventory_Order WHERE Id IN (SELECT Id FROM process.Sale)');
    EXEC (N'ALTER TABLE process.Inventory_OrderLine DROP COLUMN OrderId');
    EXEC (N'ALTER TABLE process.Inventory_OrderLine ALTER COLUMN PurchaseId uniqueidentifier NOT NULL');
    EXEC (N'ALTER TABLE process.Inventory_Order DROP COLUMN Kind');
    EXEC (N'ALTER TABLE process.Inventory_ProductionOrder DROP COLUMN ItemId, Quantity');

    -- 5. every table takes its new name; the core's registry follows
    DECLARE @names TABLE (OldName sysname, NewName sysname);
    INSERT INTO @names VALUES
        (N'Inventory_Item', N'Item'), (N'Inventory_ItemComponent', N'ItemComponent'), (N'Inventory_ItemStock', N'Stock'),
        (N'Inventory_StockMovement', N'StockMovement'), (N'Inventory_ItemImage', N'ItemImage'), (N'Inventory_Warehouse', N'Warehouse'),
        (N'Inventory_Company', N'Company'), (N'Inventory_SupplierItem', N'SupplierItem'), (N'Inventory_Order', N'Purchase'),
        (N'Inventory_OrderLine', N'PurchaseLine'), (N'Inventory_PurchaseQuote', N'PurchaseQuote'),
        (N'Inventory_PurchaseQuoteNote', N'PurchaseQuoteNote'), (N'Inventory_ProductionOrder', N'Production');
    DECLARE @old sysname, @new sysname, @from nvarchar(300);
    DECLARE tables CURSOR LOCAL FAST_FORWARD FOR SELECT OldName, NewName FROM @names WHERE OBJECT_ID(N'process.' + OldName) IS NOT NULL;
    OPEN tables;
    FETCH NEXT FROM tables INTO @old, @new;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @from = N'process.' + @old;
        EXEC sp_rename @from, @new;
        UPDATE process.DataModels SET TableName = @new WHERE TableName = @old;
        FETCH NEXT FROM tables INTO @old, @new;
    END;
    CLOSE tables;
    DEALLOCATE tables;

    -- 6. their keys, checks, defaults and indexes too (FK_Inventory_StockMovement_ItemId -> FK_StockMovement_ItemId), the
    --    longest old name first (Inventory_ItemComponent before Inventory_Item)
    DECLARE @object sysname, @table sysname, @kind char(1), @renamed sysname, @target nvarchar(400);
    DECLARE objects CURSOR LOCAL FAST_FORWARD FOR
        SELECT o.name, OBJECT_NAME(o.parent_object_id), 'O' FROM sys.objects o
        WHERE o.schema_id = SCHEMA_ID('process') AND o.type IN ('PK', 'F', 'C', 'D', 'UQ') AND o.name LIKE N'%Inventory[_]%'
        UNION ALL
        SELECT i.name, OBJECT_NAME(i.object_id), 'I' FROM sys.indexes i JOIN sys.objects t ON t.object_id = i.object_id
        WHERE t.schema_id = SCHEMA_ID('process') AND i.is_primary_key = 0 AND i.is_unique_constraint = 0 AND i.name LIKE N'%Inventory[_]%';
    OPEN objects;
    FETCH NEXT FROM objects INTO @object, @table, @kind;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SELECT TOP 1 @renamed = REPLACE(@object, OldName, NewName) FROM @names
        WHERE CHARINDEX(OldName, @object) > 0 ORDER BY LEN(OldName) DESC;
        IF @kind = 'O'
        BEGIN
            SET @target = N'process.' + QUOTENAME(@object);
            EXEC sp_rename @target, @renamed, N'OBJECT';
        END
        ELSE
        BEGIN
            SET @target = N'process.' + QUOTENAME(@table) + N'.' + QUOTENAME(@object);
            EXEC sp_rename @target, @renamed, N'INDEX';
        END;
        FETCH NEXT FROM objects INTO @object, @table, @kind;
    END;
    CLOSE objects;
    DEALLOCATE objects;

    -- 7. the rules the new tables and columns need (0001 has them for a new installation)
    EXEC (N'ALTER TABLE process.StockMovement ADD CONSTRAINT CK_StockMovement_Place CHECK (
            (WarehouseId IS NOT NULL AND ProductionId IS NULL) OR (WarehouseId IS NULL AND ProductionId IS NOT NULL))');
    EXEC (N'ALTER TABLE process.Sale ADD CONSTRAINT FK_Sale_Request FOREIGN KEY (Id) REFERENCES dbo.WorkflowInstances (Id)');
    EXEC (N'ALTER TABLE process.SaleLine ADD CONSTRAINT CK_SaleLine_Quantity CHECK (Quantity > 0),
            CONSTRAINT CK_SaleLine_Price CHECK (UnitPrice >= 0)');
    EXEC (N'ALTER TABLE process.ProductionItem ADD CONSTRAINT CK_ProductionItem_Quantity CHECK (Quantity > 0)');
    -- the default the core gave Reserved when it was added to rows already there (a new installation has none)
    IF OBJECT_ID(N'process.DF_Stock_Reserved') IS NOT NULL
        EXEC (N'ALTER TABLE process.Stock DROP CONSTRAINT DF_Stock_Reserved');
END
