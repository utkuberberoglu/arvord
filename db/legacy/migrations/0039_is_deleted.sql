/* ============================================================================
   Migration 0039: Soft-delete column IsDeleted (IsActive removed)
   ----------------------------------------------------------------------------
   User decision (2026-10-12): the column that holds "is it deleted" is named
   IsDeleted in every table (1 = deleted). The old name IsActive (1 = in use)
   got confused with the process status Active / Passive. Six tables:
   Departments, Positions, Users, TemplateWorkflows, TemplateWorkflowFields,
   Delegations. The column is renamed in place (its order doesn't change), its
   value is inverted, its default becomes 0; the "unique among the rows in use"
   indexes are rebuilt with the new column.
   TemplateWorkflowVersions.IsActive (the selected version) is not deletion: it stays.
   Customer data impact: none (the same rows stay deleted / in use; only the
   column's name and the direction of its value change). For process code the
   IsActive property in the SDK stays (computed from IsDeleted).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 39)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

-- 1. What depends on the old column: filtered unique indexes and defaults
DROP INDEX UQ_Departments_ActiveName ON dbo.Departments;
DROP INDEX UQ_Positions_ActiveName ON dbo.Positions;
DROP INDEX UQ_TplWfFields_ActiveCode ON dbo.TemplateWorkflowFields;
ALTER TABLE dbo.Departments DROP CONSTRAINT DF_Departments_IsActive;
ALTER TABLE dbo.Positions DROP CONSTRAINT DF_Positions_IsActive;
ALTER TABLE dbo.Users DROP CONSTRAINT DF_Users_IsActive;
ALTER TABLE dbo.TemplateWorkflows DROP CONSTRAINT DF_TplWorkflows_IsActive;
ALTER TABLE dbo.TemplateWorkflowFields DROP CONSTRAINT DF_TplWfFields_IsActive;
ALTER TABLE dbo.Delegations DROP CONSTRAINT DF_Delegations_IsActive;
GO

-- 2. The column is renamed in place
EXEC sp_rename N'dbo.Departments.IsActive', N'IsDeleted', N'COLUMN';
EXEC sp_rename N'dbo.Positions.IsActive', N'IsDeleted', N'COLUMN';
EXEC sp_rename N'dbo.Users.IsActive', N'IsDeleted', N'COLUMN';
EXEC sp_rename N'dbo.TemplateWorkflows.IsActive', N'IsDeleted', N'COLUMN';
EXEC sp_rename N'dbo.TemplateWorkflowFields.IsActive', N'IsDeleted', N'COLUMN';
EXEC sp_rename N'dbo.Delegations.IsActive', N'IsDeleted', N'COLUMN';
GO

-- 3. The value is inverted (in use 1 -> not deleted 0) and the new default
UPDATE dbo.Departments SET IsDeleted = CASE WHEN IsDeleted = 1 THEN 0 ELSE 1 END;
ALTER TABLE dbo.Departments ADD CONSTRAINT DF_Departments_IsDeleted DEFAULT (0) FOR IsDeleted;
UPDATE dbo.Positions SET IsDeleted = CASE WHEN IsDeleted = 1 THEN 0 ELSE 1 END;
ALTER TABLE dbo.Positions ADD CONSTRAINT DF_Positions_IsDeleted DEFAULT (0) FOR IsDeleted;
UPDATE dbo.Users SET IsDeleted = CASE WHEN IsDeleted = 1 THEN 0 ELSE 1 END;
ALTER TABLE dbo.Users ADD CONSTRAINT DF_Users_IsDeleted DEFAULT (0) FOR IsDeleted;
UPDATE dbo.TemplateWorkflows SET IsDeleted = CASE WHEN IsDeleted = 1 THEN 0 ELSE 1 END;
ALTER TABLE dbo.TemplateWorkflows ADD CONSTRAINT DF_TplWorkflows_IsDeleted DEFAULT (0) FOR IsDeleted;
UPDATE dbo.TemplateWorkflowFields SET IsDeleted = CASE WHEN IsDeleted = 1 THEN 0 ELSE 1 END;
ALTER TABLE dbo.TemplateWorkflowFields ADD CONSTRAINT DF_TplWfFields_IsDeleted DEFAULT (0) FOR IsDeleted;
UPDATE dbo.Delegations SET IsDeleted = CASE WHEN IsDeleted = 1 THEN 0 ELSE 1 END;
ALTER TABLE dbo.Delegations ADD CONSTRAINT DF_Delegations_IsDeleted DEFAULT (0) FOR IsDeleted;
GO

-- 4. Uniqueness among the rows that are not deleted
CREATE UNIQUE INDEX UQ_Departments_ActiveName ON dbo.Departments (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_Positions_ActiveName ON dbo.Positions (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TplWfFields_ActiveCode ON dbo.TemplateWorkflowFields (TemplateWorkflowId, ParentFieldId, Code) WHERE IsDeleted = 0;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (39, N'Soft-delete column IsDeleted: IsActive removed (the IsActive column of versions is separate and stays)');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
