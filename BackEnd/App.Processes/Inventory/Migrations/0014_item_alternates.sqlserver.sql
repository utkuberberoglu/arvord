/* Inventory: an item's alternates (user decision 2026-10-16). The core has just made process.ItemAlternate from Models/
   (ItemId, AlternateItemId, IsTwoWay; the pair unique) and makes its keys to Item just after this file; here the rule the
   database keeps itself - an item is not its own alternate. That a pair is one row ((B, A) not next to (A, B)) is kept by
   the code that writes: a check cannot see other rows. Runs once. */

IF OBJECT_ID(N'process.CK_ItemAlternate_NotItself') IS NULL
    ALTER TABLE process.ItemAlternate ADD
        CONSTRAINT CK_ItemAlternate_NotItself CHECK (ItemId <> AlternateItemId);
