/* Inventory: ProductionItem.Ready and InProcess (user decision 2026-10-11): how many of a production's item are made and
   how many are being made now. The core has just added the two columns (INT, 0 in the rows already there, [DefaultValue]);
   here their rule - neither is negative - and the default the core gave them on a table with rows goes (a new
   installation has none). Runs once. Since 2026-10-26 the two columns are gone (0021: the production logs say them): a
   database made after that never has them, and nothing is done here. */

IF OBJECT_ID(N'process.DF_ProductionItem_Ready') IS NOT NULL
    ALTER TABLE process.ProductionItem DROP CONSTRAINT DF_ProductionItem_Ready;
IF OBJECT_ID(N'process.DF_ProductionItem_InProcess') IS NOT NULL
    ALTER TABLE process.ProductionItem DROP CONSTRAINT DF_ProductionItem_InProcess;

IF OBJECT_ID(N'process.CK_ProductionItem_NotNegative') IS NULL
   AND COL_LENGTH('process.ProductionItem', 'Ready') IS NOT NULL AND COL_LENGTH('process.ProductionItem', 'InProcess') IS NOT NULL
    EXEC (N'ALTER TABLE process.ProductionItem ADD CONSTRAINT CK_ProductionItem_NotNegative CHECK (Ready >= 0 AND InProcess >= 0)');
