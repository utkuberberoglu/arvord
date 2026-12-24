/* ============================================================================
   Migration 0019: Adding a person to a running step (WorkflowStepAssignees)
   ----------------------------------------------------------------------------
   User decision (2026-10-04): a waiting work step can be assigned to someone at
   that moment. The assigned person is ADDED to the targets in the design (the
   original assignees can still do it); a user who can do the step right now, or
   the admin, assigns; it can be removed before the step is done, after it is
   done the record stays ("why could this person do it"). Dated delegation
   (leave etc.) is still in Delegations; this table is only for one running step.
   Its design counterpart is TemplateWorkflowStepAssignees (the rule); this is
   the person added separately to that step at runtime. No new column, a new table.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 19)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.WorkflowStepAssignees (
    Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_WfStepAssignees_Id DEFAULT (NEWSEQUENTIALID()),
    WorkflowStepId UNIQUEIDENTIFIER NOT NULL,
    UserId         UNIQUEIDENTIFIER NOT NULL,
    CreatedAt      DATETIME2(0)     NOT NULL CONSTRAINT DF_WfStepAssignees_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_WorkflowStepAssignees PRIMARY KEY (Id),
    CONSTRAINT FK_WfStepAssignees_Step FOREIGN KEY (WorkflowStepId) REFERENCES dbo.WorkflowSteps (Id),
    CONSTRAINT FK_WfStepAssignees_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT UQ_WfStepAssignees_StepUser UNIQUE (WorkflowStepId, UserId)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (19, N'A person added to a running step: WorkflowStepAssignees');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
