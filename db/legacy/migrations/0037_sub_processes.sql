/* ============================================================================
   Migration 0037: Sub-processes (TemplateWorkflowRelations, WorkflowInstanceRelations)
   ----------------------------------------------------------------------------
   User decision (2026-10-12): a step can start other processes and wait for
   them to finish. Two tables, both many-to-many:
     TemplateWorkflowRelations  (design): this step starts that process.
     WorkflowInstanceRelations  (runtime): this waiting step waits for that sub-process.
   No new step type and no column in existing tables. The tables are created
   empty; the engine and the designer don't use them yet (the next step).
   Customer data impact: none (two empty tables; no existing row changes).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 37)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.TemplateWorkflowRelations (
    Id                           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfRelations_Id DEFAULT (NEWSEQUENTIALID()),
    ParentTemplateWorkflowStepId UNIQUEIDENTIFIER NOT NULL,   -- the step that starts the sub-process
    ChildTemplateWorkflowId      UNIQUEIDENTIFIER NOT NULL,   -- the process to start
    CONSTRAINT PK_TemplateWorkflowRelations PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfRelations_ParentStep FOREIGN KEY (ParentTemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfRelations_ChildWorkflow FOREIGN KEY (ChildTemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT UQ_TplWfRelations_Pair UNIQUE (ParentTemplateWorkflowStepId, ChildTemplateWorkflowId)
);
GO

CREATE INDEX IX_TplWfRelations_ChildWorkflow ON dbo.TemplateWorkflowRelations (ChildTemplateWorkflowId);   -- "which steps start this process"
GO

CREATE TABLE dbo.WorkflowInstanceRelations (
    Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_WfInstanceRelations_Id DEFAULT (NEWSEQUENTIALID()),
    ParentWorkflowStepId    UNIQUEIDENTIFIER NOT NULL,   -- the parent process's waiting step
    ChildWorkflowInstanceId UNIQUEIDENTIFIER NOT NULL,   -- the awaited sub-process
    CONSTRAINT PK_WorkflowInstanceRelations PRIMARY KEY (Id),
    CONSTRAINT FK_WfInstanceRelations_ParentStep FOREIGN KEY (ParentWorkflowStepId) REFERENCES dbo.WorkflowSteps (Id),
    CONSTRAINT FK_WfInstanceRelations_ChildInstance FOREIGN KEY (ChildWorkflowInstanceId) REFERENCES dbo.WorkflowInstances (Id),
    CONSTRAINT UQ_WfInstanceRelations_Pair UNIQUE (ParentWorkflowStepId, ChildWorkflowInstanceId)
);
GO

CREATE INDEX IX_WfInstanceRelations_ChildInstance ON dbo.WorkflowInstanceRelations (ChildWorkflowInstanceId);   -- "which steps wait for this sub-process"
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (37, N'Sub-processes: TemplateWorkflowRelations, WorkflowInstanceRelations');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
