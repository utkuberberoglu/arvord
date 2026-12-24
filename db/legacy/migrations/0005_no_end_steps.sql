/* ============================================================================
   Migration 0005: No end step
   ----------------------------------------------------------------------------
   A process becomes Completed when no open (waiting) task is left; the engine
   checks this after every action, after opening the new steps. So End steps,
   EndStatus and the process's Rejected outcome aren't needed: an action with
   no path ends that branch. The content of the process (which action was
   taken) is read in the report.
     - End steps, the transitions leading to them and the runtime "passed
       through here" rows are deleted.
     - TemplateWorkflowSteps.EndStatus and its CHECK are removed; End drops out of StepType.
     - Rejected drops out of WorkflowInstances.Status (any becomes Completed).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 5)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

DECLARE @Ends TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Ends SELECT Id FROM dbo.TemplateWorkflowSteps WHERE StepType = N'End';

-- Runtime: End rows were only a record of passing through (they have no actions).
DELETE FROM dbo.WorkflowSteps WHERE TemplateWorkflowStepId IN (SELECT Id FROM @Ends);

-- Design: transitions to End, End's field/assignment/action rows, the End steps.
DELETE FROM dbo.TemplateWorkflowTransitions WHERE ToStepId IN (SELECT Id FROM @Ends) OR FromStepId IN (SELECT Id FROM @Ends);
DELETE FROM dbo.TemplateWorkflowStepFields WHERE TemplateWorkflowStepId IN (SELECT Id FROM @Ends);
DELETE FROM dbo.TemplateWorkflowStepAssignees WHERE TemplateWorkflowStepId IN (SELECT Id FROM @Ends);
DELETE FROM dbo.TemplateWorkflowStepActions WHERE TemplateWorkflowStepId IN (SELECT Id FROM @Ends);
DELETE FROM dbo.TemplateWorkflowSteps WHERE Id IN (SELECT Id FROM @Ends);
GO

ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT CK_TplWfSteps_EndStatus;
ALTER TABLE dbo.TemplateWorkflowSteps DROP COLUMN EndStatus;
ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT CK_TplWfSteps_StepType;
ALTER TABLE dbo.TemplateWorkflowSteps ADD CONSTRAINT CK_TplWfSteps_StepType CHECK (StepType IN (N'Start', N'Task', N'Approval', N'Condition'));
GO

UPDATE dbo.WorkflowInstances SET Status = N'Completed' WHERE Status = N'Rejected';
ALTER TABLE dbo.WorkflowInstances DROP CONSTRAINT CK_WfInstances_Status;
ALTER TABLE dbo.WorkflowInstances ADD CONSTRAINT CK_WfInstances_Status CHECK (Status IN (N'Running', N'Completed', N'Cancelled'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (5, N'No end step: End / EndStatus / Rejected removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
