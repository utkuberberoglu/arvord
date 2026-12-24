/* ============================================================================
   Migration 0054: Work tracking settings - each project's own workflows,
   former project codes, a department with its sub-departments
   ----------------------------------------------------------------------------
   User decisions (2026-10-30):
   - A project edits its own copy of a workflow; a change never reaches another
     project. TicketWorkflows.ProjectId: NULL = a template (Administration ->
     Work tracking, the start of a new project), filled = that project's own.
     A project uses only its own workflows (composite FK from
     ProjectTicketTypes, the same pattern as sprints and board columns).
   - A project's code can change; its old codes are kept so old keys and links
     (ERP-12) still open the ticket, and no other project takes them.
   - A "who" list row can cover a department and all its sub-departments
     (AssigneeType DepartmentTree); Department stays the department alone.
   Customer data impact: every project gets its own copy of each workflow its
   ticket types use (same name, initial status and moves); its ticket types
   point to the copy and the original stays as a template. Tickets keep their
   statuses; nothing a person sees changes. No other data changes.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 54)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

-- 1. Whose workflow it is (NULL = a template)
ALTER TABLE dbo.TicketWorkflows ADD ProjectId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.TicketWorkflows ADD CONSTRAINT UQ_TicketWorkflows_IdProject UNIQUE (Id, ProjectId);
ALTER TABLE dbo.TicketWorkflows ADD CONSTRAINT FK_TicketWorkflows_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id);
DROP INDEX UQ_TicketWorkflows_ActiveName ON dbo.TicketWorkflows;
CREATE UNIQUE INDEX UQ_TicketWorkflows_ActiveName ON dbo.TicketWorkflows (ProjectId, Name) WHERE IsDeleted = 0;
GO

-- 2. Every project's own copy of the workflows its types use (EXEC: the column above is new to this batch's database)
EXEC (N'
DECLARE @copies TABLE (ProjectId UNIQUEIDENTIFIER NOT NULL, FromId UNIQUEIDENTIFIER NOT NULL, ToId UNIQUEIDENTIFIER NOT NULL);

INSERT INTO @copies (ProjectId, FromId, ToId)
SELECT used.ProjectId, used.TicketWorkflowId, NEWID()
FROM (SELECT DISTINCT ptt.ProjectId, ptt.TicketWorkflowId
      FROM dbo.ProjectTicketTypes ptt
      JOIN dbo.TicketWorkflows w ON w.Id = ptt.TicketWorkflowId
      WHERE w.ProjectId IS NULL) used;

INSERT INTO dbo.TicketWorkflows (Id, Name, InitialStatusId, ProjectId)
SELECT c.ToId, w.Name, w.InitialStatusId, c.ProjectId
FROM @copies c
JOIN dbo.TicketWorkflows w ON w.Id = c.FromId;

INSERT INTO dbo.TicketWorkflowTransitions (TicketWorkflowId, Name, FromStatusId, ToStatusId)
SELECT c.ToId, t.Name, t.FromStatusId, t.ToStatusId
FROM @copies c
JOIN dbo.TicketWorkflowTransitions t ON t.TicketWorkflowId = c.FromId;

UPDATE ptt SET TicketWorkflowId = c.ToId, UpdatedAt = SYSUTCDATETIME()
FROM dbo.ProjectTicketTypes ptt
JOIN @copies c ON c.ProjectId = ptt.ProjectId AND c.FromId = ptt.TicketWorkflowId;
');
GO

-- 3. A project uses only its own workflows
ALTER TABLE dbo.ProjectTicketTypes DROP CONSTRAINT FK_ProjTicketTypes_Workflow;
ALTER TABLE dbo.ProjectTicketTypes ADD CONSTRAINT FK_ProjTicketTypes_Workflow
    FOREIGN KEY (TicketWorkflowId, ProjectId) REFERENCES dbo.TicketWorkflows (Id, ProjectId);
GO

-- 4. A project's former codes
CREATE TABLE dbo.ProjectFormerCodes (
    Code      NVARCHAR(10)     NOT NULL,   -- a code the project had before (the ERP of an old ERP-12)
    ProjectId UNIQUEIDENTIFIER NOT NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjFormerCodes_CreatedAt DEFAULT (SYSUTCDATETIME()),   -- when it stopped being the code
    CONSTRAINT PK_ProjectFormerCodes PRIMARY KEY (Code),
    CONSTRAINT FK_ProjFormerCodes_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id)
);
GO

CREATE INDEX IX_ProjFormerCodes_Project ON dbo.ProjectFormerCodes (ProjectId);
GO

-- 5. A department with its sub-departments in a "who" list
ALTER TABLE dbo.Assignees DROP CONSTRAINT CK_Assignees_Target;
ALTER TABLE dbo.Assignees ADD CONSTRAINT CK_Assignees_Target CHECK (
        (AssigneeType = N'User'              AND UserId IS NOT NULL AND PositionId IS NULL     AND DepartmentId IS NULL)
     OR (AssigneeType = N'Position'          AND UserId IS NULL     AND PositionId IS NOT NULL AND DepartmentId IS NULL)
     OR (AssigneeType IN (N'Department', N'DepartmentTree', N'DepartmentManager')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType IN (N'InitiatorManager', N'Initiator', N'Everyone')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NULL));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES
    (54, N'Work tracking settings: TicketWorkflows.ProjectId (own workflows), ProjectFormerCodes, AssigneeType DepartmentTree');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
