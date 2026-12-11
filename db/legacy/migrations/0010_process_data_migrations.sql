/* ============================================================================
   Migration 0010: Process data migration log (process.DataMigrations)
   ----------------------------------------------------------------------------
   Process models (SDK 1.7) carry relations (FK), unique keys and indexes; the
   core builds them at API startup, only by adding. Deliberate changes like
   dropping, changing a type or moving data are the process's own migration
   file: App.Processes/<Process>/Migrations/NNNN_name.sql (embedded in the
   build). Each file runs once; which one ran is kept in this table (process =
   TemplateWorkflowId, file = FileName). The record stays even if the process
   is deleted (no FK, like process.DataModels).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 10)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE process.DataMigrations (
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    FileName           NVARCHAR(200)    NOT NULL,
    AppliedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_DataMigrations_AppliedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_DataMigrations PRIMARY KEY (TemplateWorkflowId, FileName)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (10, N'Process data migration log: process.DataMigrations');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
