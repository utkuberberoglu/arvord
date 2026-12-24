/* ============================================================================
   Migration 0012: Design versions and step values
   ----------------------------------------------------------------------------
   So that a finished step's page can be opened later exactly as it was, and
   searched:
   - TemplateWorkflowVersions: a snapshot of the process's design (steps, field
     definitions, step modes, page html/css/js), JSON (Content). The same
     content is the same version: found by ContentHash (SHA-256), otherwise a
     new Number. Taken on publish, when a request starts and when a step is
     submitted (doesn't wait for publish).
   - WorkflowSteps.TemplateWorkflowVersionId: the version at the moment the
     step was submitted (the request's version = the version of its start row;
     not stored separately).
   - WorkflowSteps.FieldValues: the values of the fields visible at that step,
     after the handlers ran (field GUID -> value, JSON). Not named "Values": it
     is a reserved word in T-SQL.
   - WorkflowSteps.SearchText: the text to search (values only; no comment),
     produced by the single helper in the application. The full-text index is
     in a separate migration.
   On old rows all three columns stay NULL (the page opens with an "approximate view").
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 12)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.TemplateWorkflowVersions (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfVersions_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    Number             INT              NOT NULL,
    ContentHash        NVARCHAR(64)     NOT NULL,
    Content            NVARCHAR(MAX)    NOT NULL,
    CreatedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfVersions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowVersions PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfVersions_Template FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT UQ_TplWfVersions_Number UNIQUE (TemplateWorkflowId, Number),
    CONSTRAINT UQ_TplWfVersions_Hash UNIQUE (TemplateWorkflowId, ContentHash),
    CONSTRAINT CK_TplWfVersions_Content CHECK (ISJSON(Content) = 1)
);
GO

ALTER TABLE dbo.WorkflowSteps ADD
    TemplateWorkflowVersionId UNIQUEIDENTIFIER NULL,
    FieldValues               NVARCHAR(MAX)    NULL,
    SearchText                NVARCHAR(MAX)    NULL;
GO

ALTER TABLE dbo.WorkflowSteps ADD
    CONSTRAINT FK_WfSteps_Version FOREIGN KEY (TemplateWorkflowVersionId) REFERENCES dbo.TemplateWorkflowVersions (Id),
    CONSTRAINT CK_WfSteps_FieldValues CHECK (FieldValues IS NULL OR ISJSON(FieldValues) = 1);
GO

CREATE INDEX IX_WfSteps_Version ON dbo.WorkflowSteps (TemplateWorkflowVersionId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (12, N'Design versions and step values: TemplateWorkflowVersions, WorkflowSteps.FieldValues');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
