/* Inventory package: is Embedded in Stock the same as the value computed from the default recipes? If there is no
   difference, the result is empty.
   The numbers are per warehouse (2026-10-12): Embedded = in that warehouse, the part of the parent items that is here
   (Ready + Reserved + Embedded) x the quantity in the default recipe, recursively. Reserved is not stored (2026-10-23,
   module migration 0016): the submitted lists of unfinished productions (ProductionItemPart), in the default
   warehouse. Ready has no second record (the movement table was removed on 2026-10-11): who did what and when is in
   the process's own record. If there is a difference, StockBook.RebuildEmbedded() rebuilds Embedded from the recipes.
   Usage: sqlcmd -S ".\SQLEXPRESS" -d BPM -I -i db\dev\inventory-check.sql -W            */
SET NOCOUNT ON;

WITH Lines AS (   -- the lines of the default recipes: the item made, the part, the quantity in one of it
    SELECT r.ItemId AS ParentItemId, l.ComponentItemId, l.Quantity
    FROM process.ItemRecipeLine l
    JOIN process.ItemRecipe r ON r.Id = l.ItemRecipeId AND r.IsDefault = 1 AND r.IsDeleted = 0
), Reserved AS (  -- the submitted lists of unfinished productions, in the default warehouse
    SELECT (SELECT TOP 1 Id FROM process.Warehouse WHERE IsDefault = 1 AND IsDeleted = 0) AS WarehouseId,
           l.ItemId, SUM(l.Quantity) AS Quantity
    FROM process.ProductionItemPart l
    JOIN process.ProductionItem p ON p.Id = l.ProductionItemId
    JOIN dbo.WorkflowInstances i ON i.Id = p.ProductionId AND i.Status <> N'Completed'
    GROUP BY l.ItemId
), Own AS (       -- each item itself in each warehouse (contents excluded): Ready + Reserved
    SELECT s.WarehouseId, s.ItemId, CAST(s.Ready AS DECIMAL(38, 6)) AS Quantity FROM process.Stock s
    UNION ALL
    SELECT r.WarehouseId, r.ItemId, CAST(r.Quantity AS DECIMAL(38, 6)) FROM Reserved r
), Here AS (      -- the part of each item that is here, in each warehouse; goes down from the top level
    SELECT o.WarehouseId, o.ItemId, o.Quantity FROM Own o
    UNION ALL
    SELECT h.WarehouseId, c.ComponentItemId, CAST(h.Quantity * c.Quantity AS DECIMAL(38, 6))
    FROM Here h
    JOIN Lines c ON c.ParentItemId = h.ItemId
), FromTree AS (
    SELECT h.WarehouseId, h.ItemId, SUM(h.Quantity) AS HereTotal
    FROM Here h
    GROUP BY h.WarehouseId, h.ItemId
), OwnTotal AS (
    SELECT o.WarehouseId, o.ItemId, SUM(o.Quantity) AS Quantity
    FROM Own o
    GROUP BY o.WarehouseId, o.ItemId
)
SELECT w.Name AS Warehouse, i.Code, i.Name, ISNULL(s.Embedded, 0) AS Embedded,
       t.HereTotal - ISNULL(o.Quantity, 0) AS EmbeddedFromRecipes
FROM FromTree t
JOIN process.Item i ON i.Id = t.ItemId
JOIN process.Warehouse w ON w.Id = t.WarehouseId
LEFT JOIN OwnTotal o ON o.ItemId = t.ItemId AND o.WarehouseId = t.WarehouseId
LEFT JOIN process.Stock s ON s.ItemId = t.ItemId AND s.WarehouseId = t.WarehouseId
WHERE ISNULL(s.Embedded, 0) <> t.HereTotal - ISNULL(o.Quantity, 0)
OPTION (MAXRECURSION 100);
