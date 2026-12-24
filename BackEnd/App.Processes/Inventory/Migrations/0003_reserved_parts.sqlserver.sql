/* Inventory: production reserves its parts (user decision 2026-10-09). Reserved is now what production orders hold on
   their lines - what OnLine held (parts given by hand); the old Reserved (an order's item still to make) is not stored any
   more: it is the order's quantity less what it made. Total = Ready + Embedded + Reserved. A new installation never had
   OnLine (0001 checks the new rules): nothing to do. Runs once. */

IF COL_LENGTH('process.Inventory_ItemStock', 'OnLine') IS NOT NULL
BEGIN
    ALTER TABLE process.Inventory_ItemStock DROP CONSTRAINT CK_Inventory_ItemStock_NotNegative;
    ALTER TABLE process.Inventory_ItemStock DROP CONSTRAINT CK_Inventory_ItemStock_Total;
    EXEC (N'UPDATE process.Inventory_ItemStock SET Reserved = OnLine');
    ALTER TABLE process.Inventory_ItemStock DROP COLUMN OnLine;
    EXEC (N'ALTER TABLE process.Inventory_ItemStock ADD
        CONSTRAINT CK_Inventory_ItemStock_NotNegative CHECK (Ready >= 0 AND Embedded >= 0 AND Reserved >= 0),
        CONSTRAINT CK_Inventory_ItemStock_Total CHECK (Total = Ready + Embedded + Reserved)');
END
