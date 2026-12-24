/* ============================================================================
   Migration 0014: Versions hold the whole design; a process's single active version
   ----------------------------------------------------------------------------
   - Version = the process's whole design (steps, actions, paths, assignments,
     fields, step modes, pages) as JSON in TemplateWorkflowVersions.Content.
     Created only on Publish (v1, v2...), the created version becomes active.
   - TemplateWorkflows.ActiveVersionId: the version new requests start on
     (NULL: no new request starts). Since it is a single pointer there is at
     most one active version; the others are passive. Making a version
     active/passive is an admin's job.
   - WorkflowInstances.TemplateWorkflowVersionId: a request finishes with the
     version it started on (NULL: a request from before versions, runs on the
     current design).
   - [-] TemplateWorkflowVersions.ContentHash: the same content is found by
     comparing with the last version, no hash needed.
   - [-] WorkflowSteps.TemplateWorkflowVersionId: a step's version is its request's.
   Since 0012's content format changed, the earlier version rows are deleted
   (before this version they were created only in the development
   environment); the steps' FieldValues values stay.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 14)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

DROP INDEX IX_WfSteps_Version ON dbo.WorkflowSteps;
ALTER TABLE dbo.WorkflowSteps DROP CONSTRAINT FK_WfSteps_Version;
ALTER TABLE dbo.WorkflowSteps DROP COLUMN TemplateWorkflowVersionId;
GO

DELETE FROM dbo.TemplateWorkflowVersions;
ALTER TABLE dbo.TemplateWorkflowVersions DROP CONSTRAINT UQ_TplWfVersions_Hash;
ALTER TABLE dbo.TemplateWorkflowVersions DROP COLUMN ContentHash;
GO

ALTER TABLE dbo.TemplateWorkflows ADD ActiveVersionId UNIQUEIDENTIFIER NULL;
GO
ALTER TABLE dbo.TemplateWorkflows ADD
    CONSTRAINT FK_TplWorkflows_ActiveVersion FOREIGN KEY (ActiveVersionId) REFERENCES dbo.TemplateWorkflowVersions (Id);
GO

ALTER TABLE dbo.WorkflowInstances ADD TemplateWorkflowVersionId UNIQUEIDENTIFIER NULL;
GO
ALTER TABLE dbo.WorkflowInstances ADD
    CONSTRAINT FK_WfInstances_Version FOREIGN KEY (TemplateWorkflowVersionId) REFERENCES dbo.TemplateWorkflowVersions (Id);
CREATE INDEX IX_WfInstances_Version ON dbo.WorkflowInstances (TemplateWorkflowVersionId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (14, N'A version is the whole design; TemplateWorkflows.ActiveVersionId, WorkflowInstances.TemplateWorkflowVersionId');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
