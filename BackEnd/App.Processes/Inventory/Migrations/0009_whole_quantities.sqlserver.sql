/* Inventory: quantities are whole numbers (user decision 2026-10-11): how many of an item is INT, not DECIMAL(18,4) -
   Stock.Ready / Embedded / Reserved, and Quantity of ItemComponent, ProductionItem, PurchaseLine, SaleLine and
   PurchaseQuote. Prices stay DECIMAL(18,4). A quantity with a fraction stops the migration (nothing is rounded away):
   make those rows whole first. The checks on the columns go and come back as they were. A new installation made the
   columns INT already: nothing to do. Runs once. A database made after 2026-10-23 has no ItemComponent (0016: recipes):
   nothing to do there either. */

IF OBJECT_ID(N'process.ItemComponent') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id
               WHERE c.object_id = OBJECT_ID(N'process.Stock') AND c.name = N'Ready' AND t.name = N'decimal')
BEGIN
    DECLARE @fractions int;
    EXEC sp_executesql N'SELECT @n =
          (SELECT COUNT(*) FROM process.Stock WHERE Ready <> ROUND(Ready, 0) OR Embedded <> ROUND(Embedded, 0) OR Reserved <> ROUND(Reserved, 0))
        + (SELECT COUNT(*) FROM process.ItemComponent WHERE Quantity <> ROUND(Quantity, 0))
        + (SELECT COUNT(*) FROM process.ProductionItem WHERE Quantity <> ROUND(Quantity, 0))
        + (SELECT COUNT(*) FROM process.PurchaseLine WHERE Quantity <> ROUND(Quantity, 0))
        + (SELECT COUNT(*) FROM process.SaleLine WHERE Quantity <> ROUND(Quantity, 0))
        + (SELECT COUNT(*) FROM process.PurchaseQuote WHERE Quantity <> ROUND(Quantity, 0))', N'@n int OUTPUT', @n = @fractions OUTPUT;
    IF @fractions > 0
        THROW 50001, N'Inventory 0009: some quantities have a fraction (Stock, ItemComponent, ProductionItem, PurchaseLine, SaleLine or PurchaseQuote); make them whole numbers first.', 1;

    ALTER TABLE process.Stock DROP CONSTRAINT CK_Stock_NotNegative;
    ALTER TABLE process.ItemComponent DROP CONSTRAINT CK_ItemComponent_Quantity;
    ALTER TABLE process.ProductionItem DROP CONSTRAINT CK_ProductionItem_Quantity;
    ALTER TABLE process.PurchaseLine DROP CONSTRAINT CK_PurchaseLine_Quantity;
    ALTER TABLE process.SaleLine DROP CONSTRAINT CK_SaleLine_Quantity;
    ALTER TABLE process.PurchaseQuote DROP CONSTRAINT CK_PurchaseQuote_Quantity;

    ALTER TABLE process.Stock ALTER COLUMN Ready INT NOT NULL;
    ALTER TABLE process.Stock ALTER COLUMN Embedded INT NOT NULL;
    ALTER TABLE process.Stock ALTER COLUMN Reserved INT NOT NULL;
    ALTER TABLE process.ItemComponent ALTER COLUMN Quantity INT NOT NULL;
    ALTER TABLE process.ProductionItem ALTER COLUMN Quantity INT NOT NULL;
    ALTER TABLE process.PurchaseLine ALTER COLUMN Quantity INT NOT NULL;
    ALTER TABLE process.SaleLine ALTER COLUMN Quantity INT NOT NULL;
    ALTER TABLE process.PurchaseQuote ALTER COLUMN Quantity INT NULL;

    EXEC (N'ALTER TABLE process.Stock ADD CONSTRAINT CK_Stock_NotNegative CHECK (Ready >= 0 AND Embedded >= 0 AND Reserved >= 0)');
    EXEC (N'ALTER TABLE process.ItemComponent ADD CONSTRAINT CK_ItemComponent_Quantity CHECK (Quantity > 0)');
    EXEC (N'ALTER TABLE process.ProductionItem ADD CONSTRAINT CK_ProductionItem_Quantity CHECK (Quantity > 0)');
    EXEC (N'ALTER TABLE process.PurchaseLine ADD CONSTRAINT CK_PurchaseLine_Quantity CHECK (Quantity > 0)');
    EXEC (N'ALTER TABLE process.SaleLine ADD CONSTRAINT CK_SaleLine_Quantity CHECK (Quantity > 0)');
    EXEC (N'ALTER TABLE process.PurchaseQuote ADD CONSTRAINT CK_PurchaseQuote_Quantity CHECK (Quantity IS NULL OR Quantity > 0)');
END
