/* ============================================================================
   Migration 0038: Sub-process link as one column (WorkflowInstances.ParentWorkflowStepId)
   ----------------------------------------------------------------------------
   User decision (2026-10-12): a parent process doesn't bind to an already
   running process, it always starts a new one; every sub-process has a single
   parent. So 0037's many-to-many table (WorkflowInstanceRelations) is
   unnecessary: one column on the sub-process's row is enough - the step that
   started it (NULL = not a sub-process). The parent process is read from the
   step. The design side (TemplateWorkflowRelations) stays as it is.
   Customer data impact: none (0037's table is empty - the code that writes it
   was never released; if a row is found the migration stops, nothing is deleted).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 38)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

IF EXISTS (SELECT 1 FROM dbo.WorkflowInstanceRelations)
    THROW 50001, N'Migration 0038: dbo.WorkflowInstanceRelations is not empty; first move its rows to the WorkflowInstances.ParentWorkflowStepId column.', 1;
GO

DROP TABLE dbo.WorkflowInstanceRelations;
GO

ALTER TABLE dbo.WorkflowInstances ADD ParentWorkflowStepId UNIQUEIDENTIFIER NULL;   -- if it is a sub-process: the step that started it
GO

ALTER TABLE dbo.WorkflowInstances
    ADD CONSTRAINT FK_WfInstances_ParentStep FOREIGN KEY (ParentWorkflowStepId) REFERENCES dbo.WorkflowSteps (Id);
CREATE INDEX IX_WfInstances_ParentStep ON dbo.WorkflowInstances (ParentWorkflowStepId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (38, N'Sub-process link as one column: WorkflowInstances.ParentWorkflowStepId; WorkflowInstanceRelations removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
