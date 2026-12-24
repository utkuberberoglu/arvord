/* ============================================================================
   Migration 0002: Process engine (README decisions 2 and 8)
   ----------------------------------------------------------------------------
   - A path rule is now a C# method bound to the transition's own GUID
     (App.Processes); ConditionExpression and Priority are removed (every
     matching path is followed).
   - Form fields (TemplateWorkflowFields) and visibility per step
     (TemplateWorkflowStepFields).
   - WorkflowSteps.TemplateWorkflowTransitionId: which transition opened the task.
   - TemplateWorkflowSteps.EndStatus: the outcome of the end step.
   One transaction; on an error nothing is written. Skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 2)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

-- Transitions: the rule key is the transition's GUID; no order (every matching path is followed)
DROP INDEX IX_TplWfTransitions_FromStep ON dbo.TemplateWorkflowTransitions;
ALTER TABLE dbo.TemplateWorkflowTransitions DROP CONSTRAINT DF_TplWfTransitions_Priority;
ALTER TABLE dbo.TemplateWorkflowTransitions DROP COLUMN Priority, ConditionExpression;
CREATE INDEX IX_TplWfTransitions_FromStep ON dbo.TemplateWorkflowTransitions (FromStepId, TemplateWorkflowStepActionId);
GO

-- The end step's outcome (existing ends are taken as Completed; fixed in the design if needed)
ALTER TABLE dbo.TemplateWorkflowSteps ADD EndStatus NVARCHAR(20) NULL;
GO
-- EXEC: compiled even while NOEXEC skips it; since 0005 removes this column, written directly
-- it gives "Invalid column name" on a current database.
EXEC (N'UPDATE dbo.TemplateWorkflowSteps SET EndStatus = N''Completed'' WHERE StepType = N''End'';
ALTER TABLE dbo.TemplateWorkflowSteps ADD CONSTRAINT CK_TplWfSteps_EndStatus CHECK (
    (StepType = N''End'' AND EndStatus IN (N''Completed'', N''Rejected''))
 OR (StepType <> N''End'' AND EndStatus IS NULL));');
GO

-- Form fields
CREATE TABLE dbo.TemplateWorkflowFields (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfFields_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    Code               NVARCHAR(100)    NOT NULL,   -- code name (the property in the form class); the link is by GUID
    Label              NVARCHAR(200)    NOT NULL,
    DataType           NVARCHAR(20)     NOT NULL,
    SortOrder          INT              NOT NULL CONSTRAINT DF_TplWfFields_SortOrder DEFAULT (0),
    IsActive           BIT              NOT NULL CONSTRAINT DF_TplWfFields_IsActive DEFAULT (1),
    CreatedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfFields_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowFields PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfFields_Template FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT CK_TplWfFields_DataType CHECK (DataType IN (N'Text', N'Number', N'Decimal', N'Date', N'Bool'))
);
CREATE UNIQUE INDEX UQ_TplWfFields_ActiveCode ON dbo.TemplateWorkflowFields (TemplateWorkflowId, Code) WHERE IsActive = 1;
GO

-- Field per step: without a row the field is hidden at that step
CREATE TABLE dbo.TemplateWorkflowStepFields (
    TemplateWorkflowStepId  UNIQUEIDENTIFIER NOT NULL,
    TemplateWorkflowFieldId UNIQUEIDENTIFIER NOT NULL,
    Mode                    NVARCHAR(20)     NOT NULL,
    CreatedAt               DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfStepFields_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowStepFields PRIMARY KEY (TemplateWorkflowStepId, TemplateWorkflowFieldId),
    CONSTRAINT FK_TplWfStepFields_Step FOREIGN KEY (TemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfStepFields_Field FOREIGN KEY (TemplateWorkflowFieldId) REFERENCES dbo.TemplateWorkflowFields (Id),
    CONSTRAINT CK_TplWfStepFields_Mode CHECK (Mode IN (N'ReadOnly', N'Editable', N'Required'))
);
GO

-- Which transition opened the task (NULL = the start of the process)
ALTER TABLE dbo.WorkflowSteps ADD TemplateWorkflowTransitionId UNIQUEIDENTIFIER NULL
    CONSTRAINT FK_WfSteps_Transition FOREIGN KEY REFERENCES dbo.TemplateWorkflowTransitions (Id);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (2, N'Process engine: fields, GUID rules on transitions, EndStatus');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
