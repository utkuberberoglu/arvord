/* ============================================================================
   Migration 0032: Process groups (TemplateWorkflowGroups, TemplateWorkflows.GroupId)
   ----------------------------------------------------------------------------
   User decision (2026-10-08): a level under Processes in the menu; processes and
   their lists (Stock, Quotes...) sit in their group. The admin manages the group from the Design screen.
   Customer data impact: none (processes start without a group; the menu looks as it does today).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 32)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.TemplateWorkflowGroups (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfGroups_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(100)    NOT NULL,
    SortOrder INT              NOT NULL CONSTRAINT DF_TplWfGroups_SortOrder DEFAULT (0),   -- order in the menu
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfGroups_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowGroups PRIMARY KEY (Id),
    CONSTRAINT UQ_TplWfGroups_Name UNIQUE (Name)
);
GO

ALTER TABLE dbo.TemplateWorkflows ADD GroupId UNIQUEIDENTIFIER NULL;   -- NULL = no group
GO

ALTER TABLE dbo.TemplateWorkflows ADD CONSTRAINT FK_TplWorkflows_Group FOREIGN KEY (GroupId) REFERENCES dbo.TemplateWorkflowGroups (Id);
CREATE INDEX IX_TplWorkflows_Group ON dbo.TemplateWorkflows (GroupId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (32, N'Process groups: TemplateWorkflowGroups, TemplateWorkflows.GroupId');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
