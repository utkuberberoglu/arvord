/* ============================================================================
   Migration 0021: The start permission is in the process's start step; seeing comes from the chain
   ----------------------------------------------------------------------------
   User decision (2026-10-04): "Who can start" is in the process's design, in the
   start step's assignment list (single source; read from the live design):
   Everyone, department / position / person; the ones excluded with "-"
   (IsExcluded; used in the other steps too). The view permission is removed: a
   process is seen by its participants and the higher positions in their
   management chain (and the admin). Page permissions (page.*) are removed; the
   administration pages are still the admin's.
   Data: today's start rule is written to every process's start step (the
   process's own rule if it has one, otherwise the general rule): Everyone if it
   is open to everyone; IsGranted=1 rows as targets, IsGranted=0 rows as excluded
   targets. The behaviour doesn't change.
   Then the workflow.start, workflow.view and page.* rules (with their exceptions) are deleted.
   Customer data impact: today's start rule is written to every process's start
   step as assignment rows (to the empty ones); who can start doesn't change. The
   view and page permission rules are deleted (seeing is now participant +
   management chain + admin).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 21)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflowStepAssignees ADD
    IsExcluded BIT NOT NULL CONSTRAINT DF_TplWfStepAssignees_IsExcluded DEFAULT (0);
ALTER TABLE dbo.TemplateWorkflowStepAssignees DROP CONSTRAINT CK_TplWfStepAssignees_Target;
GO

ALTER TABLE dbo.TemplateWorkflowStepAssignees ADD CONSTRAINT CK_TplWfStepAssignees_Target CHECK (
        (AssigneeType = N'User'              AND UserId IS NOT NULL AND PositionId IS NULL     AND DepartmentId IS NULL)
     OR (AssigneeType = N'Position'          AND UserId IS NULL     AND PositionId IS NOT NULL AND DepartmentId IS NULL)
     OR (AssigneeType = N'Department'        AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType = N'DepartmentManager' AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType IN (N'InitiatorManager', N'Initiator', N'Everyone')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NULL));
GO

-- The start rule that applies to each process's start step (its own rule, otherwise the general rule).
-- Dynamic SQL: 0023 dropped IsOpenByDefault; on an applied database this script is compiled even
-- while it is skipped (NOEXEC), and the missing column would give an error. The temp table is
-- visible from dynamic SQL.
CREATE TABLE #Rules (StepId UNIQUEIDENTIFIER PRIMARY KEY, RuleId UNIQUEIDENTIFIER, IsOpen BIT);
EXEC(N'
INSERT INTO #Rules (StepId, RuleId, IsOpen)
SELECT s.Id, r.Id, r.IsOpenByDefault
FROM dbo.TemplateWorkflowSteps s
CROSS APPLY (
    SELECT TOP 1 p.Id, p.IsOpenByDefault
    FROM dbo.Permissions p
    WHERE p.Code = N''workflow.start'' AND (p.TemplateWorkflowId = s.TemplateWorkflowId OR p.TemplateWorkflowId IS NULL)
    ORDER BY CASE WHEN p.TemplateWorkflowId IS NULL THEN 1 ELSE 0 END
) r
WHERE s.StepType = N''Start''
  AND NOT EXISTS (SELECT 1 FROM dbo.TemplateWorkflowStepAssignees a WHERE a.TemplateWorkflowStepId = s.Id);');

INSERT INTO dbo.TemplateWorkflowStepAssignees (TemplateWorkflowStepId, AssigneeType, IsExcluded)
SELECT StepId, N'Everyone', 0 FROM #Rules WHERE IsOpen = 1;

INSERT INTO dbo.TemplateWorkflowStepAssignees (TemplateWorkflowStepId, AssigneeType, UserId, IsExcluded)
SELECT r.StepId, N'User', g.UserId, CASE WHEN g.IsGranted = 1 THEN 0 ELSE 1 END
FROM #Rules r JOIN dbo.UserPermissions g ON g.PermissionId = r.RuleId;

INSERT INTO dbo.TemplateWorkflowStepAssignees (TemplateWorkflowStepId, AssigneeType, PositionId, IsExcluded)
SELECT r.StepId, N'Position', g.PositionId, CASE WHEN g.IsGranted = 1 THEN 0 ELSE 1 END
FROM #Rules r JOIN dbo.PositionPermissions g ON g.PermissionId = r.RuleId;

INSERT INTO dbo.TemplateWorkflowStepAssignees (TemplateWorkflowStepId, AssigneeType, DepartmentId, IsExcluded)
SELECT r.StepId, N'Department', g.DepartmentId, CASE WHEN g.IsGranted = 1 THEN 0 ELSE 1 END
FROM #Rules r JOIN dbo.DepartmentPermissions g ON g.PermissionId = r.RuleId;

-- The rules that are no longer used, and their exceptions.
DECLARE @Gone TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Gone SELECT Id FROM dbo.Permissions
WHERE Code IN (N'workflow.start', N'workflow.view') OR Code LIKE N'page.%';
DELETE FROM dbo.UserPermissions       WHERE PermissionId IN (SELECT Id FROM @Gone);
DELETE FROM dbo.PositionPermissions   WHERE PermissionId IN (SELECT Id FROM @Gone);
DELETE FROM dbo.DepartmentPermissions WHERE PermissionId IN (SELECT Id FROM @Gone);
DELETE FROM dbo.Permissions           WHERE Id IN (SELECT Id FROM @Gone);
DROP TABLE #Rules;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (21, N'Starting in the start step: TemplateWorkflowStepAssignees.IsExcluded, Everyone; workflow.start/view, page.* removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
