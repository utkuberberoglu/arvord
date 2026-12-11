/* Inventory: the recipes' small additions (user decision 2026-10-23). The core has just added three columns, empty (NULL)
   on every row - nothing is given yet:
   - ItemRecipeLine.ScrapPercent DECIMAL(5,2): the part's own waste in this recipe (cutting a cable, 5% of it is lost);
   - ItemRecipe.LossPercent DECIMAL(5,2): the process loss of this way of making (100 started, 97 out: 3);
   - ItemRecipe.StandardSeconds DECIMAL(19,6): the cycle time of one of the item (one of its unit) made this way.
   Here, on every database, their rules: a share is 0 or more and less than 100, a time is more than zero (empty: not given).
   No number changes. Runs once. */

IF OBJECT_ID(N'process.CK_ItemRecipeLine_ScrapPercent', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemRecipeLine ADD CONSTRAINT CK_ItemRecipeLine_ScrapPercent
            CHECK (ScrapPercent IS NULL OR (ScrapPercent >= 0 AND ScrapPercent < 100))');
IF OBJECT_ID(N'process.CK_ItemRecipe_LossPercent', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemRecipe ADD CONSTRAINT CK_ItemRecipe_LossPercent
            CHECK (LossPercent IS NULL OR (LossPercent >= 0 AND LossPercent < 100))');
IF OBJECT_ID(N'process.CK_ItemRecipe_StandardSeconds', N'C') IS NULL
    EXEC (N'ALTER TABLE process.ItemRecipe ADD CONSTRAINT CK_ItemRecipe_StandardSeconds
            CHECK (StandardSeconds IS NULL OR StandardSeconds > 0)');
