/* Inventory: the rules the database keeps itself (the core made the tables and columns from Models/ just
   before this file; it adds the [References] keys and indexes just after). Runs once (process.DataMigrations).
   The module's tables are its models' names (process.Item, process.Stock ...; 2026-10-11).
   - checks: no negative stock, lists
   - codes unique among active rows (filtered: a removed item's code is free again)
   - a purchase, a sale and a production share the Id of the request they belong to
   - warehouses: the name unique among the ones not deleted, one default; warehouse types: the name unique among the
     ones not deleted (2026-10-23)
   - recipes (2026-10-23): the name unique among an item's recipes not deleted, one default per item; a line's and a
     production's list's quantity more than zero; Stock has no Reserved since then (0016)
   - ProductionItem has no Ready / InProcess since 2026-10-26 (0021: the production logs say them); Stock has no
     Embedded since then either (0024: worked out from the recipes); the suppliers' prices were PurchaseQuote until then
     (0027: SupplierPrice)
                                                                                                          */

ALTER TABLE process.Stock ADD
    CONSTRAINT CK_Stock_NotNegative CHECK (Ready >= 0);

ALTER TABLE process.ItemRecipeLine ADD
    CONSTRAINT CK_ItemRecipeLine_Quantity CHECK (Quantity > 0);

ALTER TABLE process.ProductionItemPart ADD
    CONSTRAINT CK_ProductionItemPart_Quantity CHECK (Quantity > 0),
    CONSTRAINT CK_ProductionItemPart_NotItself CHECK (ReplacesItemId IS NULL OR ReplacesItemId <> ItemId);

ALTER TABLE process.Company ADD
    CONSTRAINT CK_Company_Kind CHECK (IsCustomer = 1 OR IsSupplier = 1);

ALTER TABLE process.Purchase ADD
    CONSTRAINT FK_Purchase_Request FOREIGN KEY (Id) REFERENCES dbo.WorkflowInstances (Id);

ALTER TABLE process.PurchaseLine ADD
    CONSTRAINT CK_PurchaseLine_Quantity CHECK (Quantity > 0),
    CONSTRAINT CK_PurchaseLine_Price CHECK (UnitPrice >= 0);

ALTER TABLE process.Sale ADD
    CONSTRAINT FK_Sale_Request FOREIGN KEY (Id) REFERENCES dbo.WorkflowInstances (Id);

ALTER TABLE process.SaleLine ADD
    CONSTRAINT CK_SaleLine_Quantity CHECK (Quantity > 0),
    CONSTRAINT CK_SaleLine_Price CHECK (UnitPrice >= 0);

ALTER TABLE process.Production ADD
    CONSTRAINT FK_Production_Request FOREIGN KEY (Id) REFERENCES dbo.WorkflowInstances (Id);

ALTER TABLE process.ProductionItem ADD
    CONSTRAINT CK_ProductionItem_Quantity CHECK (Quantity > 0);

ALTER TABLE process.ProductionRelation ADD
    CONSTRAINT CK_ProductionRelation_NotItself CHECK (ParentProductionId <> ChildProductionId);

ALTER TABLE process.SupplierPrice ADD
    CONSTRAINT CK_SupplierPrice_Price CHECK (UnitPrice >= 0),
    CONSTRAINT CK_SupplierPrice_Quantity CHECK (Quantity IS NULL OR Quantity > 0);
GO

CREATE UNIQUE INDEX UQ_Item_ActiveCode ON process.Item (Code) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_Company_ActiveCode ON process.Company (Code) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_Warehouse_ActiveName ON process.Warehouse (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_Warehouse_Default ON process.Warehouse (IsDefault) WHERE IsDefault = 1 AND IsDeleted = 0;
CREATE UNIQUE INDEX UQ_WarehouseType_ActiveName ON process.WarehouseType (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_ItemRecipe_ActiveName ON process.ItemRecipe (ItemId, Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_ItemRecipe_Default ON process.ItemRecipe (ItemId) WHERE IsDefault = 1 AND IsDeleted = 0;
