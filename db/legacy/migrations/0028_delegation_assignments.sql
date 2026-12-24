/* ============================================================================
   Migration 0028: Delegations in assignments
   ----------------------------------------------------------------------------
   User decision (2026-10-07): the "to whom" of both delegations is an assignment
   too (person, position, department; "-" excluded).
     Delegations.AssignmentId              dated delegation: FromUser's work also
                                           falls to the people in the list (ToUserId removed)
     WorkflowSteps.DelegationAssignmentId  the list a running step is handed over
                                           to at that moment (WorkflowStepDelegations removed)
   Data: each delegation's ToUserId becomes a single person row in its own
   assignment; each step's WorkflowStepDelegations rows move to that step's
   assignment with the same Ids. The old column and table are dropped.
   Customer data impact: none, the behaviour is the same; the rows move.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 28)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Delegations ADD AssignmentId UNIQUEIDENTIFIER NULL;
ALTER TABLE dbo.WorkflowSteps ADD DelegationAssignmentId UNIQUEIDENTIFIER NULL;
GO

-- Data. The old column and table are read through dynamic SQL: an applied database doesn't have them.
EXEC(N'
DECLARE @Vekalet TABLE (DelegationId UNIQUEIDENTIFIER PRIMARY KEY, AssignmentId UNIQUEIDENTIFIER NOT NULL);
INSERT INTO @Vekalet (DelegationId, AssignmentId) SELECT Id, NEWID() FROM dbo.Delegations;
INSERT INTO dbo.Assignments (Id, CreatedAt)
SELECT m.AssignmentId, d.CreatedAt FROM @Vekalet m JOIN dbo.Delegations d ON d.Id = m.DelegationId;
INSERT INTO dbo.Assignees (AssignmentId, AssigneeType, UserId, CreatedAt)
SELECT m.AssignmentId, N''User'', d.ToUserId, d.CreatedAt FROM @Vekalet m JOIN dbo.Delegations d ON d.Id = m.DelegationId;
UPDATE d SET AssignmentId = m.AssignmentId FROM dbo.Delegations d JOIN @Vekalet m ON m.DelegationId = d.Id;

DECLARE @Adim TABLE (StepId UNIQUEIDENTIFIER PRIMARY KEY, AssignmentId UNIQUEIDENTIFIER NOT NULL);
INSERT INTO @Adim (StepId, AssignmentId) SELECT x.WorkflowStepId, NEWID() FROM (SELECT DISTINCT WorkflowStepId FROM dbo.WorkflowStepDelegations) x;
INSERT INTO dbo.Assignments (Id, CreatedAt)
SELECT m.AssignmentId, (SELECT MIN(x.CreatedAt) FROM dbo.WorkflowStepDelegations x WHERE x.WorkflowStepId = m.StepId) FROM @Adim m;
INSERT INTO dbo.Assignees (Id, AssignmentId, AssigneeType, UserId, CreatedAt)
SELECT x.Id, m.AssignmentId, N''User'', x.UserId, x.CreatedAt FROM dbo.WorkflowStepDelegations x JOIN @Adim m ON m.StepId = x.WorkflowStepId;
UPDATE s SET DelegationAssignmentId = m.AssignmentId FROM dbo.WorkflowSteps s JOIN @Adim m ON m.StepId = s.Id;');
GO

ALTER TABLE dbo.Delegations DROP CONSTRAINT CK_Delegations_NotSelf;
ALTER TABLE dbo.Delegations DROP CONSTRAINT FK_Delegations_ToUser;
ALTER TABLE dbo.Delegations DROP COLUMN ToUserId;
ALTER TABLE dbo.Delegations ALTER COLUMN AssignmentId UNIQUEIDENTIFIER NOT NULL;
DROP TABLE dbo.WorkflowStepDelegations;
GO

ALTER TABLE dbo.Delegations ADD CONSTRAINT FK_Delegations_Assignment
    FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id);
ALTER TABLE dbo.WorkflowSteps ADD CONSTRAINT FK_WfSteps_DelegationAssignment
    FOREIGN KEY (DelegationAssignmentId) REFERENCES dbo.Assignments (Id);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (28, N'Delegations in assignments: Delegations.AssignmentId, WorkflowSteps.DelegationAssignmentId; ToUserId and WorkflowStepDelegations removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
