/* ============================================================================
   Migration 0036: Step type Approval removed (TemplateWorkflowSteps.StepType)
   ----------------------------------------------------------------------------
   User decision (2026-10-12): the Approval step worked exactly like Task (both
   wait for someone to act; there was no difference in behaviour in the code),
   only its name was different. The only waiting step type left is Task. A
   step's name and actions tell what it is for.
   Customer data impact: Approval steps become Task - in the live design
   (TemplateWorkflowSteps) and in the content of the saved versions
   (TemplateWorkflowVersions.Content: "type":"Approval" -> "type":"Task"; a
   format migration). The behaviour doesn't change: the same people, the same
   actions, the same paths; running processes continue from where they are.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 36)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflowSteps DROP CONSTRAINT CK_TplWfSteps_StepType;
GO

UPDATE dbo.TemplateWorkflowSteps SET StepType = N'Task' WHERE StepType = N'Approval';
GO

-- Saved versions: the step type is stored in the content as "type":"Approval" (no other "type" takes this value).
UPDATE dbo.TemplateWorkflowVersions
SET Content = REPLACE(Content, N'"type":"Approval"', N'"type":"Task"')
WHERE Content LIKE N'%"type":"Approval"%';
GO

ALTER TABLE dbo.TemplateWorkflowSteps ADD CONSTRAINT CK_TplWfSteps_StepType
    CHECK (StepType IN (N'Start', N'Task', N'Condition'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (36, N'Step type Approval removed: Task');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
