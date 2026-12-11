/* Inventory: productions under productions (user decision 2026-10-11). The core has just made process.ProductionRelation
   (Production to itself, many to many: ParentProductionId, ChildProductionId) from Models/; here its rule: a production
   is not under itself. A new installation has it already (0001): nothing to do. Runs once. */

IF OBJECT_ID(N'process.CK_ProductionRelation_NotItself') IS NULL
    ALTER TABLE process.ProductionRelation ADD
        CONSTRAINT CK_ProductionRelation_NotItself CHECK (ParentProductionId <> ChildProductionId);
