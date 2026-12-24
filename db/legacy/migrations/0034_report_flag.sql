/* ============================================================================
   Migration 0034: Reports (TemplateWorkflows.IsReport)
   ----------------------------------------------------------------------------
   User decision (2026-10-09): a report is a process - its design, page and code
   are the same; it has a single step (only Start), isn't started, opens directly
   from the menu and leaves no record. Chosen when it is created, doesn't change later.
   Customer data impact: none (existing processes are not reports: 0).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 34)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflows ADD IsReport BIT NOT NULL CONSTRAINT DF_TplWorkflows_IsReport DEFAULT (0);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (34, N'Reports: TemplateWorkflows.IsReport');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
