/* Inventory: purchases and sales on one ground (user decisions 2026-10-26). The two have the same shape: a header with the
   company, its person (ContactId), the currency (CurrencyId), the payment days agreed, until when the offer holds
   (ValidUntil) and the other side's own number (ExternalReference) - a sale also its billing and shipping address -, and
   lines with the quantity, the unit price, DiscountPercent and TaxPercent as agreed (a sale's line also UnitCost). Totals
   are worked out, not stored. The suppliers' prices were called PurchaseQuote, though each row is a price, not a quote
   document: the table is SupplierPrice now (same model), its notes SupplierPriceNote, and a purchase line points to the
   price it was chosen from by SupplierPriceId. The core has just added the new columns (NULL where rows were already
   there). Here:
   1. Purchase, Sale, SupplierPrice (PurchaseQuote) and PriceList: the currency's text code becomes the currency's row - a
      code no currency has becomes a currency of its own (2 decimals; name it later), an empty one the default currency;
      CurrencyId becomes NOT NULL (a key or index the core may already have made on it goes first; the core makes it again
      after this file) and the text column goes;
   2. PurchaseLine.QuoteId becomes SupplierPriceId, and the note's QuoteId too (then NOT NULL);
   3. the tables PurchaseQuote and PurchaseQuoteNote, their keys, indexes and rules take the names SupplierPrice and
      SupplierPriceNote, and process.DataModels follows;
   4. the payment days are not negative; a line's discount and tax are 0-100 and a sale line's cost not negative;
   5. a purchase's or a sale's person is a person of its company: (CompanyId, ContactId) -> CompanyContact.
   No number changes. Runs once. Since 2026-11-25 TaxPercent is gone (0030: a line points to its tax): a database made after
   that never has it, so the lines' two rules of 4 are not made here - 0030 makes them. */

-- 1. currencies: the text code becomes the currency's row
DECLARE @tables TABLE (TableName sysname);
INSERT INTO @tables VALUES (N'Purchase'), (N'Sale'), (N'PriceList'), (N'PurchaseQuote'), (N'SupplierPrice');
DELETE t FROM @tables t WHERE OBJECT_ID(N'process.' + t.TableName, N'U') IS NULL OR COL_LENGTH(N'process.' + t.TableName, 'Currency') IS NULL;

DECLARE @table sysname, @sql nvarchar(max);
DECLARE currencyTables CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @tables;
OPEN currencyTables;
FETCH NEXT FROM currencyTables INTO @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'INSERT INTO process.Currency (Id, Code, Name, Decimals, IsDefault, IsDeleted, CreatedAt)
                 SELECT NEWID(), x.Code, x.Code, 2, 0, 0, SYSUTCDATETIME()
                 FROM (SELECT DISTINCT UPPER(LTRIM(RTRIM(Currency))) AS Code FROM process.' + QUOTENAME(@table) + N'
                       WHERE LTRIM(RTRIM(Currency)) <> N'''') x
                 WHERE NOT EXISTS (SELECT 1 FROM process.Currency c WHERE c.Code = x.Code);
                 UPDATE t SET CurrencyId = c.Id
                 FROM process.' + QUOTENAME(@table) + N' t
                 JOIN process.Currency c ON c.Code = COALESCE(NULLIF(UPPER(LTRIM(RTRIM(t.Currency))), N''''),
                                                              (SELECT TOP 1 d.Code FROM process.Currency d WHERE d.IsDefault = 1 AND d.IsDeleted = 0))
                 WHERE t.CurrencyId IS NULL;';
    EXEC (@sql);

    SET @sql = N'';
    -- the rules and defaults on the text column, and the keys and indexes the core may have made on the new one
    SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(k.name) + N'; '
    FROM sys.check_constraints k
    WHERE k.parent_object_id = OBJECT_ID(N'process.' + @table) AND k.definition LIKE N'%[[]Currency]%';
    SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.' + @table) AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'Currency';
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.' + @table) AND name = N'CurrencyId' AND is_nullable = 1)
    BEGIN
        SELECT @sql += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
        FROM sys.foreign_keys fk
        WHERE fk.parent_object_id = OBJECT_ID(N'process.' + @table)
          AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                      AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'CurrencyId');
        SELECT @sql += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.' + QUOTENAME(@table) + N'; '
        FROM sys.indexes i
        WHERE i.object_id = OBJECT_ID(N'process.' + @table) AND i.is_primary_key = 0 AND i.name IS NOT NULL
          AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                      AND COL_NAME(ic.object_id, ic.column_id) = N'CurrencyId');
        SET @sql += N'ALTER TABLE process.' + QUOTENAME(@table) + N' ALTER COLUMN CurrencyId uniqueidentifier NOT NULL; ';
    END
    SET @sql += N'ALTER TABLE process.' + QUOTENAME(@table) + N' DROP COLUMN Currency;';
    EXEC (@sql);
    FETCH NEXT FROM currencyTables INTO @table;
END
CLOSE currencyTables;
DEALLOCATE currencyTables;

-- 2. a purchase line's and a note's price: QuoteId -> SupplierPriceId
DECLARE @drop nvarchar(max);
IF COL_LENGTH('process.PurchaseLine', 'QuoteId') IS NOT NULL
BEGIN
    EXEC (N'UPDATE process.PurchaseLine SET SupplierPriceId = QuoteId WHERE SupplierPriceId IS NULL');
    SET @drop = N'';
    SELECT @drop += N'ALTER TABLE process.PurchaseLine DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.PurchaseLine')
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                  AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'QuoteId');
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.PurchaseLine; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.PurchaseLine') AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) = N'QuoteId');
    SET @drop += N'ALTER TABLE process.PurchaseLine DROP COLUMN QuoteId;';
    EXEC (@drop);
END

DECLARE @note sysname = CASE WHEN OBJECT_ID(N'process.PurchaseQuoteNote', N'U') IS NOT NULL THEN N'PurchaseQuoteNote' ELSE N'SupplierPriceNote' END;
IF COL_LENGTH(N'process.' + @note, 'QuoteId') IS NOT NULL
BEGIN
    EXEC (N'UPDATE process.' + @note + N' SET SupplierPriceId = QuoteId WHERE SupplierPriceId IS NULL');
    SET @drop = N'';
    SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(@note) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'process.' + @note)
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                  AND COL_NAME(c.parent_object_id, c.parent_column_id) IN (N'QuoteId', N'SupplierPriceId'));
    SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.' + QUOTENAME(@note) + N'; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.' + @note) AND i.is_primary_key = 0 AND i.name IS NOT NULL
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) IN (N'QuoteId', N'SupplierPriceId'));
    SET @drop += N'ALTER TABLE process.' + QUOTENAME(@note) + N' DROP COLUMN QuoteId; '
               + N'ALTER TABLE process.' + QUOTENAME(@note) + N' ALTER COLUMN SupplierPriceId uniqueidentifier NOT NULL;';
    EXEC (@drop);
END

-- 3. the tables' names
DECLARE @rename nvarchar(max);
IF OBJECT_ID(N'process.PurchaseQuote', N'U') IS NOT NULL
BEGIN
    EXEC sp_rename N'process.PurchaseQuote', N'SupplierPrice';
    SET @rename = N'';
    SELECT @rename += N'EXEC sp_rename N''process.' + o.name + N''', N''' + REPLACE(o.name, N'PurchaseQuote', N'SupplierPrice') + N''', N''OBJECT''; '
    FROM sys.objects o
    WHERE o.parent_object_id = OBJECT_ID(N'process.SupplierPrice') AND o.name LIKE N'%PurchaseQuote%';
    SELECT @rename += N'EXEC sp_rename N''process.SupplierPrice.' + i.name + N''', N''' + REPLACE(i.name, N'PurchaseQuote', N'SupplierPrice') + N''', N''INDEX''; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.SupplierPrice') AND i.name LIKE N'%PurchaseQuote%'
      AND i.is_primary_key = 0 AND i.is_unique_constraint = 0;
    EXEC (@rename);
    UPDATE process.DataModels SET TableName = N'SupplierPrice' WHERE ModelId = '37904c84-e01b-43b8-81a5-285f45ad221e';
END
IF OBJECT_ID(N'process.PurchaseQuoteNote', N'U') IS NOT NULL
BEGIN
    EXEC sp_rename N'process.PurchaseQuoteNote', N'SupplierPriceNote';
    SET @rename = N'';
    SELECT @rename += N'EXEC sp_rename N''process.' + o.name + N''', N''' + REPLACE(o.name, N'PurchaseQuoteNote', N'SupplierPriceNote') + N''', N''OBJECT''; '
    FROM sys.objects o
    WHERE o.parent_object_id = OBJECT_ID(N'process.SupplierPriceNote') AND o.name LIKE N'%PurchaseQuoteNote%';
    SELECT @rename += N'EXEC sp_rename N''process.SupplierPriceNote.' + i.name + N''', N''' + REPLACE(i.name, N'PurchaseQuoteNote', N'SupplierPriceNote') + N''', N''INDEX''; '
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'process.SupplierPriceNote') AND i.name LIKE N'%PurchaseQuoteNote%'
      AND i.is_primary_key = 0 AND i.is_unique_constraint = 0;
    EXEC (@rename);
    UPDATE process.DataModels SET TableName = N'SupplierPriceNote' WHERE ModelId = 'd9f861b0-209b-4da9-8462-32522d8f85ea';
END

-- 4. the documents' rules
IF OBJECT_ID(N'process.CK_Purchase_PaymentDays', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Purchase ADD CONSTRAINT CK_Purchase_PaymentDays CHECK (PaymentDays IS NULL OR PaymentDays >= 0)');
IF OBJECT_ID(N'process.CK_Sale_PaymentDays', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Sale ADD CONSTRAINT CK_Sale_PaymentDays CHECK (PaymentDays IS NULL OR PaymentDays >= 0)');
IF OBJECT_ID(N'process.CK_PurchaseLine_Terms', N'C') IS NULL AND COL_LENGTH('process.PurchaseLine', 'TaxPercent') IS NOT NULL
    EXEC (N'ALTER TABLE process.PurchaseLine ADD CONSTRAINT CK_PurchaseLine_Terms
            CHECK ((DiscountPercent IS NULL OR DiscountPercent BETWEEN 0 AND 100) AND (TaxPercent IS NULL OR TaxPercent BETWEEN 0 AND 100))');
IF OBJECT_ID(N'process.CK_SaleLine_Terms', N'C') IS NULL AND COL_LENGTH('process.SaleLine', 'TaxPercent') IS NOT NULL
    EXEC (N'ALTER TABLE process.SaleLine ADD CONSTRAINT CK_SaleLine_Terms
            CHECK ((DiscountPercent IS NULL OR DiscountPercent BETWEEN 0 AND 100) AND (TaxPercent IS NULL OR TaxPercent BETWEEN 0 AND 100)
               AND (UnitCost IS NULL OR UnitCost >= 0))');

-- 5. a document's person is a person of its company
IF OBJECT_ID(N'process.FK_Purchase_ContactOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Purchase ADD CONSTRAINT FK_Purchase_ContactOfCompany
            FOREIGN KEY (CompanyId, ContactId) REFERENCES process.CompanyContact (CompanyId, ContactId)');
IF OBJECT_ID(N'process.FK_Sale_ContactOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Sale ADD CONSTRAINT FK_Sale_ContactOfCompany
            FOREIGN KEY (CompanyId, ContactId) REFERENCES process.CompanyContact (CompanyId, ContactId)');
