/* Inventory: PurchaseLine.Received, SaleLine.Delivered and ProductionItem.Made go (user decision 2026-10-11; an earlier 0006
   had brought them in place of the movements). Nothing keeps how much of a line has come or gone, and a production is made
   in one go. Only a database that ran that earlier 0006 has them; elsewhere nothing to do. Runs once. */

DECLARE @drop nvarchar(max) = N'';
SELECT @drop += N'ALTER TABLE process.' + QUOTENAME(OBJECT_NAME(o.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(o.name) + N'; '
FROM sys.objects o
WHERE o.name IN (N'CK_PurchaseLine_Received', N'DF_PurchaseLine_Received', N'CK_SaleLine_Delivered', N'DF_SaleLine_Delivered',
                 N'CK_ProductionItem_Made', N'DF_ProductionItem_Made')
  AND o.schema_id = SCHEMA_ID(N'process');
EXEC (@drop);

IF COL_LENGTH('process.PurchaseLine', 'Received') IS NOT NULL ALTER TABLE process.PurchaseLine DROP COLUMN Received;
IF COL_LENGTH('process.SaleLine', 'Delivered') IS NOT NULL ALTER TABLE process.SaleLine DROP COLUMN Delivered;
IF COL_LENGTH('process.ProductionItem', 'Made') IS NOT NULL ALTER TABLE process.ProductionItem DROP COLUMN Made;
