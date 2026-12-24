/* ============================================================================
   Migration 0015: The active version, on the version's own row
   ----------------------------------------------------------------------------
   TemplateWorkflows.ActiveVersionId from 0014 (a pointer from the process to a
   version) is removed: it created a circular relation and could point to
   another process's version. A version already points to its process
   (TemplateWorkflowId); the active one is marked on its own row:
   TemplateWorkflowVersions.IsActive. At most one active version per process
   is guaranteed by a filtered unique index (UQ_TplWfVersions_Active).
   The version the pointer pointed to is carried over as active.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 15)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflowVersions ADD
    IsActive BIT NOT NULL CONSTRAINT DF_TplWfVersions_IsActive DEFAULT (0);
GO

-- Dynamic: an applied DB doesn't have the column, and NOEXEC still compiles the batch.
EXEC (N'UPDATE v SET IsActive = 1
      FROM dbo.TemplateWorkflowVersions v
      JOIN dbo.TemplateWorkflows t ON t.ActiveVersionId = v.Id;');
GO

ALTER TABLE dbo.TemplateWorkflows DROP CONSTRAINT FK_TplWorkflows_ActiveVersion;
ALTER TABLE dbo.TemplateWorkflows DROP COLUMN ActiveVersionId;
GO

CREATE UNIQUE INDEX UQ_TplWfVersions_Active ON dbo.TemplateWorkflowVersions (TemplateWorkflowId) WHERE IsActive = 1;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (15, N'The active version on its own row: TemplateWorkflowVersions.IsActive');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
