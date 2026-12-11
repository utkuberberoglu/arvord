/* ============================================================================
   Migration 0001: SchemaVersions
   ----------------------------------------------------------------------------
   Baseline: the schema up to 2026-09-29 (including IsRoot, the nullable
   Positions.DepartmentId and the permission catalog). From now on every schema
   change is a numbered, idempotent script in this folder and is applied the
   same way to both our database and the customer's. schema.sql stays the
   source of a fresh install and writes the latest version to SchemaVersions.

   Running (all in order; the applied ones skip themselves):
     Get-ChildItem db\migrations\*.sql | Sort-Object Name | ForEach-Object {
       sqlcmd -S <server> -d BPM -I -b -i $_.FullName }
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

-- If the table exists, version 1 exists too (this script or schema.sql created it). The table can't be
-- queried here: an old database doesn't have it yet.
IF OBJECT_ID(N'dbo.SchemaVersions') IS NOT NULL
    SET NOEXEC ON;
GO

CREATE TABLE dbo.SchemaVersions (
    Version   INT           NOT NULL,
    Name      NVARCHAR(200) NOT NULL,
    AppliedAt DATETIME2(0)  NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_SchemaVersions PRIMARY KEY (Version)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (1, N'Baseline (2026-09-29)');
GO

SET NOEXEC OFF;
GO
