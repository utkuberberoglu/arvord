/* ============================================================================
   Migration 0040: A row's own timestamps (UpdatedAt, the missing CreatedAt)
   ----------------------------------------------------------------------------
   User decision (2026-10-12): when a row changed is written in its own table
   (known without looking at the audit log). Every table whose rows change, or
   can change, in place has UpdatedAt (NULL: never changed); the application
   fills it from one place when saving (TimestampInterceptor). Departments,
   Positions, Users and TemplateWorkflows already had the column (the first
   three never wrote it); here it is added to the others. The two tables
   without a creation time get CreatedAt. Tables written once and never changed
   (Actors, Assignments, WorkflowStepActions, Files, AuditLogs,
   TemplateWorkflowRelations) get no UpdatedAt.
   Customer data impact: none (UpdatedAt starts empty; on the existing rows of
   Permissions and TemplateWorkflowRelations CreatedAt becomes the moment of
   this migration - the real creation time is unknown).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 40)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Permissions ADD
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Permissions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowRelations ADD
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_TplWfRelations_CreatedAt DEFAULT (SYSUTCDATETIME());
GO

ALTER TABLE dbo.TemplateWorkflowGroups ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowSteps ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowStepActions ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowSchedules ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowTransitions ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowFields ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowStepFields ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.TemplateWorkflowVersions ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.Assignees ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.WorkflowInstances ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.WorkflowSteps ADD UpdatedAt DATETIME2(0) NULL;
ALTER TABLE dbo.Delegations ADD UpdatedAt DATETIME2(0) NULL;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (40, N'Row times: UpdatedAt in every table that can change; Permissions and TemplateWorkflowRelations CreatedAt');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
