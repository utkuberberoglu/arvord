/* ============================================================================
   Migration 0025: Step timer (Timer); the time limit (Time limit) removed
   ----------------------------------------------------------------------------
   User decision (2026-10-07): if a Task/Approval step waits for a given time,
   the system takes the chosen action itself (Timer). The old "Time limit"
   (TemplateWorkflowSteps.DueHours, WorkflowSteps.DueAt) was only information
   (an overdue mark); it is removed, Timer takes its place.
     TemplateWorkflowSteps.TimerMinutes + TimerActionId: both filled or both
       empty; the action is an action of the same step (the application checks).
     WorkflowSteps.TimerProblem: the timer tried the action but couldn't take it
       (the reason); when filled it doesn't try again, the step waits for a
       human. The moment it expires isn't stored: the step's opening
       (CreatedAt) + TimerMinutes.
     WorkflowStepActions.ActorType: who took the action - User (a person, UserId
       filled) or Timer (the system, UserId empty); the database allows no other combination.
   Customer data impact: the time limits in the designs and the due dates of
   running steps are deleted (they were for information only, nothing ran by
   them); all existing actions get ActorType = User.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 25)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

-- Design: the time limit is removed, the timer comes in.
ALTER TABLE dbo.TemplateWorkflowSteps DROP COLUMN DueHours;
ALTER TABLE dbo.TemplateWorkflowSteps ADD
    TimerMinutes  INT              NULL,
    TimerActionId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.TemplateWorkflowSteps ADD
    CONSTRAINT FK_TplWfSteps_TimerAction FOREIGN KEY (TimerActionId) REFERENCES dbo.TemplateWorkflowStepActions (Id),
    CONSTRAINT CK_TplWfSteps_Timer CHECK (
        (TimerMinutes IS NULL AND TimerActionId IS NULL)
     OR (TimerMinutes > 0 AND TimerActionId IS NOT NULL));
GO

-- Runtime: the due date is removed, the reason for an action the timer couldn't take comes in.
ALTER TABLE dbo.WorkflowSteps DROP COLUMN DueAt;
ALTER TABLE dbo.WorkflowSteps ADD TimerProblem NVARCHAR(400) NULL;
GO

-- Who took the action: a person or the timer.
ALTER TABLE dbo.WorkflowStepActions ADD
    ActorType NVARCHAR(20) NOT NULL CONSTRAINT DF_WfStepActions_ActorType DEFAULT (N'User');
ALTER TABLE dbo.WorkflowStepActions ALTER COLUMN UserId UNIQUEIDENTIFIER NULL;
GO

-- Dynamic SQL: 0029 removes these columns (ActorType, UserId -> ActorId); the script is compiled even while skipped.
EXEC(N'ALTER TABLE dbo.WorkflowStepActions ADD CONSTRAINT CK_WfStepActions_Actor CHECK (
        (ActorType = N''User''  AND UserId IS NOT NULL)
     OR (ActorType = N''Timer'' AND UserId IS NULL));');
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (25, N'Step timer: TimerMinutes/TimerActionId, TimerProblem, ActorType; DueHours/DueAt removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
