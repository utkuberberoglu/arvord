/* ============================================================================
   Migration 0009: Record choice field (DataType Reference)
   ----------------------------------------------------------------------------
   New field type Reference: a record chosen from a table. Its value in
   FormData is { "id": "<record-guid>", "text": "<display name at the moment it
   was chosen>" } (linked by Id, the name is a snapshot of that moment). No new
   column; only Reference is added to the DataType CHECK. A table column can't
   be Reference (for now).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 9)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflowFields DROP CONSTRAINT CK_TplWfFields_DataType;
ALTER TABLE dbo.TemplateWorkflowFields ADD CONSTRAINT CK_TplWfFields_DataType
    CHECK (DataType IN (N'Text', N'Number', N'Decimal', N'Date', N'Bool', N'Table', N'Reference'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (9, N'Record choice field: DataType Reference');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
