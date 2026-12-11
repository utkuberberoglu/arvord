/* ============================================================================
   Migration 0026: Assignments (Assignments + Assignees)
   ----------------------------------------------------------------------------
   User decision (2026-10-07): the "who" lists in one structure. An assignment
   (Assignments) is a list; its assignees (Assignees) can be a person, position,
   department, department manager, initiator, initiator's manager or everyone
   ("-": excluded). The place that needs the list keeps a single GUID:
     TemplateWorkflowSteps.AssignmentId       who does the step (at Start: who starts)
     TemplateWorkflowSteps.WatchAssignmentId  who watches the step
   Later the permissions and delegation bind to the same structure too (no new table needed).
   Data: each step's TemplateWorkflowStepAssignees rows move to one assignment,
   its TemplateWorkflowStepWatchers rows to a second assignment, with the same
   Ids (the version contents carry the same Ids); the two old tables are dropped.
   Customer data impact: none, the behaviour is the same; the rows move.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 26)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.Assignments (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Assignments_Id DEFAULT (NEWSEQUENTIALID()),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_Assignments_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Assignments PRIMARY KEY (Id)
);
GO

CREATE TABLE dbo.Assignees (
    Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Assignees_Id DEFAULT (NEWSEQUENTIALID()),
    AssignmentId UNIQUEIDENTIFIER NOT NULL,
    AssigneeType NVARCHAR(30)     NOT NULL,
    UserId       UNIQUEIDENTIFIER NULL,
    PositionId   UNIQUEIDENTIFIER NULL,
    DepartmentId UNIQUEIDENTIFIER NULL,
    IsExcluded   BIT              NOT NULL CONSTRAINT DF_Assignees_IsExcluded DEFAULT (0),
    CreatedAt    DATETIME2(0)     NOT NULL CONSTRAINT DF_Assignees_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Assignees PRIMARY KEY (Id),
    CONSTRAINT FK_Assignees_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id) ON DELETE CASCADE,
    CONSTRAINT FK_Assignees_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_Assignees_Position FOREIGN KEY (PositionId) REFERENCES dbo.Positions (Id),
    CONSTRAINT FK_Assignees_Department FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments (Id),
    CONSTRAINT CK_Assignees_Target CHECK (
        (AssigneeType = N'User'              AND UserId IS NOT NULL AND PositionId IS NULL     AND DepartmentId IS NULL)
     OR (AssigneeType = N'Position'          AND UserId IS NULL     AND PositionId IS NOT NULL AND DepartmentId IS NULL)
     OR (AssigneeType = N'Department'        AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType = N'DepartmentManager' AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType IN (N'InitiatorManager', N'Initiator', N'Everyone')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NULL))
);
GO

CREATE UNIQUE INDEX UQ_Assignees_Target ON dbo.Assignees (AssignmentId, AssigneeType, UserId, PositionId, DepartmentId);
GO

ALTER TABLE dbo.TemplateWorkflowSteps ADD
    AssignmentId      UNIQUEIDENTIFIER NULL,
    WatchAssignmentId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.TemplateWorkflowSteps ADD
    CONSTRAINT FK_TplWfSteps_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT FK_TplWfSteps_WatchAssignment FOREIGN KEY (WatchAssignmentId) REFERENCES dbo.Assignments (Id);
GO

-- Data: per step one assignment (who does it) and one assignment (who watches); the rows keep their Ids.
-- The old tables are read through dynamic SQL: an applied database doesn't have them, and the script is
-- compiled even while it is skipped.
EXEC(N'
DECLARE @Map TABLE (StepId UNIQUEIDENTIFIER PRIMARY KEY, AssignmentId UNIQUEIDENTIFIER, WatchId UNIQUEIDENTIFIER);
INSERT INTO @Map (StepId, AssignmentId, WatchId)
SELECT s.Id,
       CASE WHEN EXISTS (SELECT 1 FROM dbo.TemplateWorkflowStepAssignees a WHERE a.TemplateWorkflowStepId = s.Id) THEN NEWID() END,
       CASE WHEN EXISTS (SELECT 1 FROM dbo.TemplateWorkflowStepWatchers w WHERE w.TemplateWorkflowStepId = s.Id) THEN NEWID() END
FROM dbo.TemplateWorkflowSteps s;

INSERT INTO dbo.Assignments (Id) SELECT AssignmentId FROM @Map WHERE AssignmentId IS NOT NULL;
INSERT INTO dbo.Assignments (Id) SELECT WatchId FROM @Map WHERE WatchId IS NOT NULL;

INSERT INTO dbo.Assignees (Id, AssignmentId, AssigneeType, UserId, PositionId, DepartmentId, IsExcluded, CreatedAt)
SELECT a.Id, m.AssignmentId, a.AssigneeType, a.UserId, a.PositionId, a.DepartmentId, a.IsExcluded, a.CreatedAt
FROM dbo.TemplateWorkflowStepAssignees a JOIN @Map m ON m.StepId = a.TemplateWorkflowStepId;

INSERT INTO dbo.Assignees (Id, AssignmentId, AssigneeType, UserId, PositionId, DepartmentId, IsExcluded, CreatedAt)
SELECT w.Id, m.WatchId, w.WatcherType, w.UserId, w.PositionId, w.DepartmentId, w.IsExcluded, w.CreatedAt
FROM dbo.TemplateWorkflowStepWatchers w JOIN @Map m ON m.StepId = w.TemplateWorkflowStepId;

UPDATE s SET AssignmentId = m.AssignmentId, WatchAssignmentId = m.WatchId
FROM dbo.TemplateWorkflowSteps s JOIN @Map m ON m.StepId = s.Id;');
GO

DROP TABLE dbo.TemplateWorkflowStepWatchers;
DROP TABLE dbo.TemplateWorkflowStepAssignees;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (26, N'Assignments: Assignments + Assignees; TemplateWorkflowStepAssignees/Watchers removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
