/* ============================================================================
   Migration 0004: Several assignments per step
   ----------------------------------------------------------------------------
   The step's single assignment (TemplateWorkflowSteps.AssigneeType +
   AssigneeUserId / AssigneePositionId / AssigneeDepartmentId) moves to the new
   TemplateWorkflowStepAssignees table (one row per target) and the old columns
   are removed; the assignment lives in one place. Everyone who matches any of
   the targets sees the task, the first action closes the step.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 4)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.TemplateWorkflowStepAssignees (
    Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfStepAssignees_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowStepId UNIQUEIDENTIFIER NOT NULL,
    AssigneeType           NVARCHAR(30)     NOT NULL,
    UserId                 UNIQUEIDENTIFIER NULL,
    PositionId             UNIQUEIDENTIFIER NULL,
    DepartmentId           UNIQUEIDENTIFIER NULL,
    CreatedAt              DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfStepAssignees_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowStepAssignees PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfStepAssignees_Step FOREIGN KEY (TemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfStepAssignees_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_TplWfStepAssignees_Position FOREIGN KEY (PositionId) REFERENCES dbo.Positions (Id),
    CONSTRAINT FK_TplWfStepAssignees_Department FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments (Id),
    CONSTRAINT CK_TplWfStepAssignees_Target CHECK (
        (AssigneeType = N'User'              AND UserId IS NOT NULL AND PositionId IS NULL     AND DepartmentId IS NULL)
     OR (AssigneeType = N'Position'          AND UserId IS NULL     AND PositionId IS NOT NULL AND DepartmentId IS NULL)
     OR (AssigneeType = N'Department'        AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType = N'DepartmentManager' AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType IN (N'InitiatorManager', N'Initiator')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NULL))
);
GO

CREATE UNIQUE INDEX UQ_TplWfStepAssignees_Target
    ON dbo.TemplateWorkflowStepAssignees (TemplateWorkflowStepId, AssigneeType, UserId, PositionId, DepartmentId);
GO

-- Today's single assignments go to the new table (with the step's creation time). EXEC: compiled even
-- while NOEXEC skips it; since the columns are removed below, written directly it errors on a current database.
EXEC (N'INSERT INTO dbo.TemplateWorkflowStepAssignees (TemplateWorkflowStepId, AssigneeType, UserId, PositionId, DepartmentId, CreatedAt)
SELECT Id, AssigneeType, AssigneeUserId, AssigneePositionId, AssigneeDepartmentId, CreatedAt
FROM dbo.TemplateWorkflowSteps
WHERE AssigneeType IS NOT NULL;');
GO

ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT CK_TplWfSteps_Assignee;
ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT FK_TplWfSteps_AssigneeUser;
ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT FK_TplWfSteps_AssigneePosition;
ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT FK_TplWfSteps_AssigneeDepartment;
ALTER TABLE dbo.TemplateWorkflowSteps DROP COLUMN AssigneeType, AssigneeUserId, AssigneePositionId, AssigneeDepartmentId;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (4, N'Several assignees per step: TemplateWorkflowStepAssignees');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
