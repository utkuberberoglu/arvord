/* ============================================================================
   Migration 0003: Template status (Draft / Published)
   ----------------------------------------------------------------------------
   A process created in the designer starts as Draft and can't be started; once
   it passes validation it is published with Publish. IsActive keeps the meaning
   "deleted" (two separate meanings, two columns). Existing templates become
   Published because they are in use.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 3)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflows ADD Status NVARCHAR(20) NOT NULL
    CONSTRAINT DF_TplWorkflows_Status DEFAULT (N'Draft');
GO

UPDATE dbo.TemplateWorkflows SET Status = N'Published';
ALTER TABLE dbo.TemplateWorkflows ADD CONSTRAINT CK_TplWorkflows_Status CHECK (Status IN (N'Draft', N'Published'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (3, N'Template status: Draft / Published');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
