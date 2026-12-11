/* ============================================================================
   Migration 0018: Request numbers start from 1 (1, 2, 3 ...)
   ----------------------------------------------------------------------------
   User decision (2026-10-04): the request number counts up from 1, not from
   100001; when there is a problem, people go to the admin with this number. The
   SEQUENCE is recreated to start from 1 (the same START WITH as a fresh install),
   existing requests are renumbered 1, 2, 3 ... in start order (StartedAt, Id)
   and the counter continues from one more than the largest number. No new column.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 18)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.WorkflowInstances DROP CONSTRAINT DF_WfInstances_RequestNumber;
DROP SEQUENCE dbo.RequestNumbers;
GO

CREATE SEQUENCE dbo.RequestNumbers AS BIGINT START WITH 1 INCREMENT BY 1 NO CACHE;
GO

WITH Numbered AS (
    SELECT RequestNumber, ROW_NUMBER() OVER (ORDER BY StartedAt, Id) AS N
    FROM dbo.WorkflowInstances
)
UPDATE Numbered SET RequestNumber = N;
GO

DECLARE @next BIGINT = (SELECT ISNULL(MAX(RequestNumber), 0) + 1 FROM dbo.WorkflowInstances);
DECLARE @sql NVARCHAR(200) = N'ALTER SEQUENCE dbo.RequestNumbers RESTART WITH ' + CAST(@next AS NVARCHAR(20));
EXEC (@sql);
GO

ALTER TABLE dbo.WorkflowInstances ADD
    CONSTRAINT DF_WfInstances_RequestNumber DEFAULT (NEXT VALUE FOR dbo.RequestNumbers) FOR RequestNumber;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (18, N'Request numbers from 1: dbo.RequestNumbers START WITH 1');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
