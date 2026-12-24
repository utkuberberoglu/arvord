/* ============================================================================
   Migration 0007: Table fields (repeated rows)
   ----------------------------------------------------------------------------
   New field type Table: like expense items or order lines. Its columns are
   fields too: TemplateWorkflowFields.ParentFieldId points to the table they
   belong to. The table's value in FormData is an array of rows, each row
   column GUID -> value (the GUID principle is kept). Tables don't nest. Code
   name uniqueness is now separate at the top level and among each table's
   columns.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 7)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflowFields ADD ParentFieldId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.TemplateWorkflowFields ADD CONSTRAINT FK_TplWfFields_Parent
    FOREIGN KEY (ParentFieldId) REFERENCES dbo.TemplateWorkflowFields (Id);
ALTER TABLE dbo.TemplateWorkflowFields DROP CONSTRAINT CK_TplWfFields_DataType;
ALTER TABLE dbo.TemplateWorkflowFields ADD CONSTRAINT CK_TplWfFields_DataType
    CHECK (DataType IN (N'Text', N'Number', N'Decimal', N'Date', N'Bool', N'Table'));
ALTER TABLE dbo.TemplateWorkflowFields ADD CONSTRAINT CK_TplWfFields_TableTopLevel
    CHECK (NOT (DataType = N'Table' AND ParentFieldId IS NOT NULL));
GO

DROP INDEX UQ_TplWfFields_ActiveCode ON dbo.TemplateWorkflowFields;
CREATE UNIQUE INDEX UQ_TplWfFields_ActiveCode ON dbo.TemplateWorkflowFields (TemplateWorkflowId, ParentFieldId, Code) WHERE IsActive = 1;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (7, N'Table fields: ParentFieldId, DataType Table');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
