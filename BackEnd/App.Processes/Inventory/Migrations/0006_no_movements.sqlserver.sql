/* Inventory: StockMovement goes (user decision 2026-10-11). Who did what and when is the processes' own record. A new
   installation never had it: nothing to do. Runs once. */

IF OBJECT_ID(N'process.StockMovement') IS NOT NULL
BEGIN
    DROP TABLE process.StockMovement;
    DELETE FROM process.DataModels WHERE ModelId = '02065c61-9449-4168-a53b-fc3d34431374';   -- StockMovement
END
