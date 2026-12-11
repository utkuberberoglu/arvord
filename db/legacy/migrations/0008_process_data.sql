/* ============================================================================
   Migration 0008: Process data models (process schema)
   ----------------------------------------------------------------------------
   Process code keeps its own business data (balance, items, master data) in
   [DataModel] classes. The core generates the tables from the model at API
   startup: process.<Process>_<Model>; it only adds (new table, new NULL
   column), never drops a column or changes a type. process.DataModels records
   which model GUID owns which table (the table stays the same even if the
   class name changes). dbo belongs only to the core; process code doesn't
   write to dbo.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 8)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

EXEC (N'CREATE SCHEMA process AUTHORIZATION dbo');
GO

CREATE TABLE process.DataModels (
    ModelId   UNIQUEIDENTIFIER NOT NULL,
    TableName NVARCHAR(128)    NOT NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_DataModels_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_DataModels_UpdatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_DataModels PRIMARY KEY (ModelId),
    CONSTRAINT UQ_DataModels_TableName UNIQUE (TableName)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (8, N'Process data models: process schema, process.DataModels');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
