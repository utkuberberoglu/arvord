/* ============================================================================
   Migration 0013: Search index (full text, WorkflowSteps.SearchText)
   ----------------------------------------------------------------------------
   Word search in old requests: a SQL Server full-text index on SearchText
   (inverted index; no LIKE). The catalog is accent-insensitive (letters with a cedilla, dot or
   circumflex are the same as their plain forms); the application removes the dotted/dotless I difference
   when it writes SearchText. Language 1055 (Turkish). IX_WfSteps_CreatedAt for sorting.

   The full-text component comes with the server setup (on SQL Server Express
   "Express with Advanced Services"). If it isn't installed, the index step is
   SKIPPED and a warning is printed; the search screen stays off. When the
   component is installed later, this script is run again: the index part
   checks itself on every run (full-text DDL doesn't run inside a transaction;
   that's why this migration isn't one transaction, every step of it is
   idempotent).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WfSteps_CreatedAt' AND object_id = OBJECT_ID(N'dbo.WorkflowSteps'))
    CREATE INDEX IX_WfSteps_CreatedAt ON dbo.WorkflowSteps (CreatedAt);
GO

IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'BpmSearch')
        EXEC (N'CREATE FULLTEXT CATALOG BpmSearch WITH ACCENT_SENSITIVITY = OFF');
    IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.WorkflowSteps'))
        EXEC (N'CREATE FULLTEXT INDEX ON dbo.WorkflowSteps (SearchText LANGUAGE 1055) KEY INDEX PK_WorkflowSteps ON BpmSearch WITH CHANGE_TRACKING AUTO');
END
ELSE
    PRINT N'WARNING: Full-Text Search is not installed on this server; the search index was not created and the search screen stays off. Install the component and run this script again.';
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 13)
    INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (13, N'Search index: WorkflowSteps.SearchText full text');
GO
