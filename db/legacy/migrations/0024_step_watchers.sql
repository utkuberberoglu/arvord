/* ============================================================================
   Migration 0024: Step watchers (TemplateWorkflowStepWatchers)
   ----------------------------------------------------------------------------
   User decision (2026-10-07): a Task/Approval step can have watchers; they
   can't do the step but they follow it: while the step waits, it shows up in
   the "You can watch" list on the process home pages (whom it waits for, since
   when), when the step is done it leaves the list; their right to see the
   process stays. A step can have several watchers. The target format is the
   same as the assignment's (one resolver): person, position, department,
   department manager, initiator, initiator's manager; excluding with "-"
   (IsExcluded). Everyone can't be a watcher.
   Customer data impact: none (a new, empty table).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 24)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.TemplateWorkflowStepWatchers (
    Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfStepWatchers_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowStepId UNIQUEIDENTIFIER NOT NULL,
    WatcherType            NVARCHAR(30)     NOT NULL,
    UserId                 UNIQUEIDENTIFIER NULL,
    PositionId             UNIQUEIDENTIFIER NULL,
    DepartmentId           UNIQUEIDENTIFIER NULL,
    IsExcluded             BIT              NOT NULL CONSTRAINT DF_TplWfStepWatchers_IsExcluded DEFAULT (0),
    CreatedAt              DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfStepWatchers_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowStepWatchers PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfStepWatchers_Step FOREIGN KEY (TemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfStepWatchers_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_TplWfStepWatchers_Position FOREIGN KEY (PositionId) REFERENCES dbo.Positions (Id),
    CONSTRAINT FK_TplWfStepWatchers_Department FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments (Id),
    CONSTRAINT CK_TplWfStepWatchers_Target CHECK (
        (WatcherType = N'User'              AND UserId IS NOT NULL AND PositionId IS NULL     AND DepartmentId IS NULL)
     OR (WatcherType = N'Position'          AND UserId IS NULL     AND PositionId IS NOT NULL AND DepartmentId IS NULL)
     OR (WatcherType = N'Department'        AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (WatcherType = N'DepartmentManager' AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (WatcherType IN (N'InitiatorManager', N'Initiator')
                                            AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NULL))
);
GO

CREATE UNIQUE INDEX UQ_TplWfStepWatchers_Target
    ON dbo.TemplateWorkflowStepWatchers (TemplateWorkflowStepId, WatcherType, UserId, PositionId, DepartmentId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (24, N'Step watchers: TemplateWorkflowStepWatchers');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
