/* ============================================================================
   Development: DELETES a process (template + all its requests + versions) (physically)
   ----------------------------------------------------------------------------
   For the development database only; it doesn't go to the customer, it is not a migration.
   The process's code (App.Processes/<Process>/) is deleted separately by hand. Other processes may use its tables
   (the page designer's Tables list says "Used by"): their code names its classes and stops compiling when that folder goes,
   so change their code first - this script does not check it.
     sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i db\dev\delete-process.sql -v Process="Process name"
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @Tpl TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Tpl SELECT Id FROM dbo.TemplateWorkflows WHERE Name = N'$(Process)';

DECLARE @Instances TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Instances SELECT Id FROM dbo.WorkflowInstances WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl);

DECLARE @Actions TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Actions SELECT WorkflowStepActionId FROM dbo.WorkflowSteps
WHERE WorkflowInstanceId IN (SELECT Id FROM @Instances) AND WorkflowStepActionId IS NOT NULL;

-- The lists the steps were delegated to at that moment: after the steps are deleted (a step points to its list).
DECLARE @StepLists TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @StepLists SELECT DelegationAssignmentId FROM dbo.WorkflowSteps
WHERE WorkflowInstanceId IN (SELECT Id FROM @Instances) AND DelegationAssignmentId IS NOT NULL;
-- Sub-processes: the processes this process's steps started lose their parent (before the steps; they are not deleted).
UPDATE dbo.WorkflowInstances SET ParentWorkflowStepId = NULL
WHERE ParentWorkflowStepId IN (SELECT Id FROM dbo.WorkflowSteps WHERE WorkflowInstanceId IN (SELECT Id FROM @Instances));
DELETE FROM dbo.WorkflowSteps WHERE WorkflowInstanceId IN (SELECT Id FROM @Instances);
DELETE FROM dbo.Assignments WHERE Id IN (SELECT Id FROM @StepLists);   -- the assignees go with it via the FK
DELETE FROM dbo.WorkflowStepActions WHERE Id IN (SELECT Id FROM @Actions);
DELETE FROM dbo.WorkflowInstances WHERE Id IN (SELECT Id FROM @Instances);

-- Sub-process design: the ones this process's steps start, and the steps (of other processes) that start this one.
DELETE FROM dbo.TemplateWorkflowRelations
WHERE ChildTemplateWorkflowId IN (SELECT Id FROM @Tpl)
   OR ParentTemplateWorkflowStepId IN (SELECT Id FROM dbo.TemplateWorkflowSteps WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl));
DELETE sf FROM dbo.TemplateWorkflowStepFields sf
JOIN dbo.TemplateWorkflowSteps s ON s.Id = sf.TemplateWorkflowStepId
WHERE s.TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE FROM dbo.TemplateWorkflowFields WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE t FROM dbo.TemplateWorkflowTransitions t
JOIN dbo.TemplateWorkflowSteps s ON s.Id = t.FromStepId
WHERE s.TemplateWorkflowId IN (SELECT Id FROM @Tpl);
-- The steps' assignments (who does, who watches): after the steps are deleted (a step points to its assignment).
DECLARE @Assignments TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Assignments
SELECT AssignmentId FROM dbo.TemplateWorkflowSteps WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl) AND AssignmentId IS NOT NULL
UNION SELECT WatchAssignmentId FROM dbo.TemplateWorkflowSteps WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl) AND WatchAssignmentId IS NOT NULL;
-- The assignments of the process's own permission rules (the rule goes with the process, its assignment after it).
INSERT INTO @Assignments
SELECT AssignmentId FROM dbo.Permissions WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl) AND AssignmentId IS NOT NULL;
DELETE FROM dbo.Permissions WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl);
-- The process's schedules (bound to the Start action) and their actors: after the requests are deleted.
DECLARE @Schedules TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Schedules SELECT sc.Id FROM dbo.TemplateWorkflowSchedules sc
JOIN dbo.TemplateWorkflowStepActions a ON a.Id = sc.TemplateWorkflowStepActionId
JOIN dbo.TemplateWorkflowSteps s ON s.Id = a.TemplateWorkflowStepId
WHERE s.TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE FROM dbo.TemplateWorkflowSchedules WHERE Id IN (SELECT Id FROM @Schedules);
DELETE FROM dbo.Actors WHERE Id IN (SELECT Id FROM @Schedules)
    AND NOT EXISTS (SELECT 1 FROM dbo.WorkflowStepActions w WHERE w.ActorId = dbo.Actors.Id);
-- The timer is bound to the step's own action: the link is cleared first.
UPDATE dbo.TemplateWorkflowSteps SET TimerMinutes = NULL, TimerActionId = NULL WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE a FROM dbo.TemplateWorkflowStepActions a
JOIN dbo.TemplateWorkflowSteps s ON s.Id = a.TemplateWorkflowStepId
WHERE s.TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE FROM dbo.TemplateWorkflowSteps WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE FROM dbo.Assignments WHERE Id IN (SELECT Id FROM @Assignments);   -- the assignees go with it via the FK
DELETE FROM dbo.TemplateWorkflowVersions WHERE TemplateWorkflowId IN (SELECT Id FROM @Tpl);
DELETE FROM dbo.TemplateWorkflows WHERE Id IN (SELECT Id FROM @Tpl);

COMMIT TRANSACTION;
GO

PRINT N'$(Process): template, requests and versions deleted.';
