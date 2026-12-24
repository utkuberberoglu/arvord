/* ============================================================================
   Migration 0017: Process status OnDesign / Active / Passive
   ----------------------------------------------------------------------------
   User decision (2026-10-04): Publish was split in two. The designer only
   saves a version; the admin chooses which version new requests start on and
   whether the process takes new requests. TemplateWorkflows.Status now means
   "does the process take new requests" (can't be derived, the admin's
   decision); which version is still on the version's own row
   (TemplateWorkflowVersions.IsActive). In Passive the selected version is
   kept. No new column; the CHECK and the default change.
   Data: Draft -> OnDesign; Published + a selected version -> Active;
   Published + versions but none selected -> Passive (the newest version is
   selected); Published + no version at all -> Active (the API makes v1 at
   startup and selects it).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 17)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.TemplateWorkflows DROP CONSTRAINT CK_TplWorkflows_Status;
ALTER TABLE dbo.TemplateWorkflows DROP CONSTRAINT DF_TplWorkflows_Status;
GO

-- First the status (by the selected version), then the newest version is selected in a stopped process.
UPDATE t SET Status =
    CASE
        WHEN t.Status = N'Draft' THEN N'OnDesign'
        WHEN EXISTS (SELECT 1 FROM dbo.TemplateWorkflowVersions v WHERE v.TemplateWorkflowId = t.Id AND v.IsActive = 1) THEN N'Active'
        WHEN EXISTS (SELECT 1 FROM dbo.TemplateWorkflowVersions v WHERE v.TemplateWorkflowId = t.Id) THEN N'Passive'
        ELSE N'Active'
    END
FROM dbo.TemplateWorkflows t;

UPDATE v SET IsActive = 1
FROM dbo.TemplateWorkflowVersions v
JOIN dbo.TemplateWorkflows t ON t.Id = v.TemplateWorkflowId
WHERE t.Status = N'Passive'
  AND NOT EXISTS (SELECT 1 FROM dbo.TemplateWorkflowVersions a WHERE a.TemplateWorkflowId = t.Id AND a.IsActive = 1)
  AND v.Number = (SELECT MAX(m.Number) FROM dbo.TemplateWorkflowVersions m WHERE m.TemplateWorkflowId = t.Id);
GO

ALTER TABLE dbo.TemplateWorkflows ADD CONSTRAINT DF_TplWorkflows_Status DEFAULT (N'OnDesign') FOR Status;
ALTER TABLE dbo.TemplateWorkflows ADD CONSTRAINT CK_TplWorkflows_Status CHECK (Status IN (N'OnDesign', N'Active', N'Passive'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (17, N'Process status: OnDesign / Active / Passive');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
