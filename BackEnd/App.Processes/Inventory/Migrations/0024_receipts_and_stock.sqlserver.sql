/* Inventory: receipts and deliveries as rows, Embedded not stored (user decision 2026-10-26). The core has just made
   process.PurchaseReceipt (how many of a purchase line a receiving step took in) and process.SaleDelivery (how many of a sale
   line a delivering step sent out); who and when are the steps' own record, how much of an order has come or gone is their
   total. Receipts and deliveries before today stay only in their steps' forms - none is made up here. Stock keeps only
   Ready: what is inside the items still here (Embedded) is worked out from the default recipes when it is read. Here:
   1. a receipt's and a delivery's quantity is more than zero;
   2. on a database with Stock.Embedded: its rule and any default on it go, the column goes, and Stock's rule comes back for
      Ready alone (a new installation has it from 0001).
   No Ready changes. Runs once. */

IF OBJECT_ID(N'process.CK_PurchaseReceipt_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.PurchaseReceipt ADD CONSTRAINT CK_PurchaseReceipt_Quantity CHECK (Quantity > 0)');
IF OBJECT_ID(N'process.CK_SaleDelivery_Quantity', N'C') IS NULL
    EXEC (N'ALTER TABLE process.SaleDelivery ADD CONSTRAINT CK_SaleDelivery_Quantity CHECK (Quantity > 0)');

IF COL_LENGTH('process.Stock', 'Embedded') IS NOT NULL
BEGIN
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.Stock DROP CONSTRAINT ' + QUOTENAME(k.name) + N'; '
    FROM sys.check_constraints k
    WHERE k.parent_object_id = OBJECT_ID(N'process.Stock') AND k.definition LIKE N'%[[]Embedded]%';
    SELECT @drop += N'ALTER TABLE process.Stock DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.Stock') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'Embedded';
    EXEC (@drop);
    EXEC (N'ALTER TABLE process.Stock DROP COLUMN Embedded');
END
IF OBJECT_ID(N'process.CK_Stock_NotNegative', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Stock ADD CONSTRAINT CK_Stock_NotNegative CHECK (Ready >= 0)');
