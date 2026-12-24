/* ============================================================================
   Migration 0006: Action visibility (first visit / revisit)
   ----------------------------------------------------------------------------
   Since a path can return to a step (especially to Start), an action can be
   hidden on the first visit or on a revisit of the step: for example at Start
   "Resubmit" isn't shown on the first submission, and "Submit" isn't shown
   when it was sent back. Revisit = the process already has an earlier opened
   row of the same template step. Both 0 (default): always visible; both can't
   be 1 at once. The backend decides (the task page shows only the visible
   ones, the engine rejects a hidden one).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 6)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflowStepActions ADD
    HideOnFirstVisit BIT NOT NULL CONSTRAINT DF_TplWfStepActs_HideOnFirstVisit DEFAULT (0),
    HideOnRevisit    BIT NOT NULL CONSTRAINT DF_TplWfStepActs_HideOnRevisit DEFAULT (0);
GO

ALTER TABLE dbo.TemplateWorkflowStepActions ADD CONSTRAINT CK_TplWfStepActs_Visible
    CHECK (NOT (HideOnFirstVisit = 1 AND HideOnRevisit = 1));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (6, N'Action visibility: HideOnFirstVisit / HideOnRevisit');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
