/* ============================================================================
   Migration 0020: Permission rules (per process, open / closed to everyone)
   ----------------------------------------------------------------------------
   User decision (2026-10-04): a permission = a Permissions row = a rule: code +
   optional process (TemplateWorkflowId; NULL = general rule) + default
   (IsOpenByDefault: 1 = everyone, exceptions IsGranted=0; 0 = nobody, exceptions
   IsGranted=1). The exceptions stay in today's three link tables, those don't
   change. If the process has no rule of its own, the general rule applies (the
   layers don't mix). Permissions.Name is removed (the display name is English,
   in one place in the code). New codes: workflow.view (seeing everyone's records
   in the process) and page codes (page.*). Existing rows get IsOpenByDefault = 0:
   today's meaning, the same behaviour.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 20)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Permissions DROP CONSTRAINT UQ_Permissions_Code;
ALTER TABLE dbo.Permissions DROP COLUMN Name;
ALTER TABLE dbo.Permissions ADD
    TemplateWorkflowId UNIQUEIDENTIFIER NULL,
    IsOpenByDefault    BIT              NOT NULL CONSTRAINT DF_Permissions_IsOpenByDefault DEFAULT (0);
GO

ALTER TABLE dbo.Permissions ADD
    CONSTRAINT FK_Permissions_TemplateWorkflow FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id) ON DELETE CASCADE,
    CONSTRAINT UQ_Permissions_CodeProcess UNIQUE (Code, TemplateWorkflowId);
GO

-- New general codes (with their defaults). The admin always has all of them.
-- Dynamic SQL: 0023 dropped IsOpenByDefault; on an applied database this script is compiled even
-- while it is skipped (NOEXEC), and the missing column would give an error.
EXEC(N'
INSERT INTO dbo.Permissions (Code, IsOpenByDefault)
SELECT c.Code, c.IsOpenByDefault
FROM (VALUES
    (N''workflow.view'',        CAST(0 AS BIT)),
    (N''page.organization'',    CAST(0 AS BIT)),
    (N''page.delegations'',     CAST(0 AS BIT)),
    (N''page.process-monitor'', CAST(0 AS BIT)),
    (N''page.permissions'',     CAST(0 AS BIT)),
    (N''page.search'',          CAST(1 AS BIT))
) AS c (Code, IsOpenByDefault)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Permissions p WHERE p.Code = c.Code AND p.TemplateWorkflowId IS NULL);');
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (20, N'Permission rules: Permissions.TemplateWorkflowId, IsOpenByDefault; Name removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
