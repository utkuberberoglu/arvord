/* ============================================================================
   Migration 0016: Step comment removed (WorkflowSteps.Comment)
   ----------------------------------------------------------------------------
   User decision (2026-10-03): no comment is written when an action is taken;
   the box on the task and start pages, the column in the flow history and the
   database column are removed. Since the SDK contract only grows,
   ActionRequest/ValidationRequest.Comment and App.Sdk.Tables.WorkflowStep.Comment
   stay and always come as NULL ([Obsolete]).
   The comments in the column are deleted. One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 16)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.WorkflowSteps DROP COLUMN Comment;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (16, N'Step comment removed: WorkflowSteps.Comment');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
