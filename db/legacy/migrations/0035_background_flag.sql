/* ============================================================================
   Migration 0035: Background processes (TemplateWorkflows.IsBackground)
   ----------------------------------------------------------------------------
   User decision (2026-10-09): some processes aren't visible on screen, they are
   started in the background (scheduled start, API). They don't appear in the
   menu or in the "Start new process" window. Chosen when created, doesn't
   change later. A process can't be both a report and a background process at
   once (CK_TplWorkflows_Kind).
   Customer data impact: none (existing processes are not background: 0).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 35)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflows ADD IsBackground BIT NOT NULL CONSTRAINT DF_TplWorkflows_IsBackground DEFAULT (0);
GO

ALTER TABLE dbo.TemplateWorkflows ADD CONSTRAINT CK_TplWorkflows_Kind CHECK (IsReport = 0 OR IsBackground = 0);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (35, N'Background processes: TemplateWorkflows.IsBackground');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
