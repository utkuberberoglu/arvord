/* Inventory: "Producing" is called "Reserved" (user decision 2026-10-09: the column and the screen say the same).
   The core has just added Reserved (0 in the rows already there, [DefaultValue]); here the numbers move over and the
   old column goes. A new installation never had Producing (0001 checks Reserved): nothing to do. Runs once. */

IF COL_LENGTH('process.Inventory_ItemStock', 'Producing') IS NOT NULL
BEGIN
    EXEC (N'UPDATE process.Inventory_ItemStock SET Reserved = Producing');
    ALTER TABLE process.Inventory_ItemStock DROP CONSTRAINT CK_Inventory_ItemStock_NotNegative;
    ALTER TABLE process.Inventory_ItemStock DROP COLUMN Producing;
    EXEC (N'ALTER TABLE process.Inventory_ItemStock ADD CONSTRAINT CK_Inventory_ItemStock_NotNegative
        CHECK (Ready >= 0 AND Embedded >= 0 AND OnLine >= 0 AND Reserved >= 0)');
END
