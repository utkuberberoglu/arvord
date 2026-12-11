/* ============================================================================
   Migration 0022: WorkflowStepAssignees -> WorkflowStepDelegations
   ----------------------------------------------------------------------------
   User decision (2026-10-04): adding a person to a running step at that moment
   is not an assignment but a delegation per step: the person who can do the
   step (or the admin) hands that step over to someone else as well, and can
   still do it themselves. Assignment stays in the design
   (TemplateWorkflowStepAssignees). Only the name changes: the table and
   constraint names. The columns and the data stay the same.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 22)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

EXEC sp_rename N'dbo.WorkflowStepAssignees', N'WorkflowStepDelegations';
EXEC sp_rename N'dbo.PK_WorkflowStepAssignees', N'PK_WorkflowStepDelegations', N'OBJECT';
EXEC sp_rename N'dbo.UQ_WfStepAssignees_StepUser', N'UQ_WfStepDelegations_StepUser', N'OBJECT';
EXEC sp_rename N'dbo.DF_WfStepAssignees_Id', N'DF_WfStepDelegations_Id', N'OBJECT';
EXEC sp_rename N'dbo.DF_WfStepAssignees_CreatedAt', N'DF_WfStepDelegations_CreatedAt', N'OBJECT';
EXEC sp_rename N'dbo.FK_WfStepAssignees_Step', N'FK_WfStepDelegations_Step', N'OBJECT';
EXEC sp_rename N'dbo.FK_WfStepAssignees_User', N'FK_WfStepDelegations_User', N'OBJECT';
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (22, N'Step delegation: WorkflowStepAssignees -> WorkflowStepDelegations');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
