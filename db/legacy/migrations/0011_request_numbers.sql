/* ============================================================================
   Migration 0011: Request number (WorkflowInstances.RequestNumber)
   ----------------------------------------------------------------------------
   Every request gets a short, unique number made of digits only (shown on
   pages, typed in search). The database generates the number: SEQUENCE
   dbo.RequestNumbers + a column default (NEXT VALUE FOR). Existing requests
   are numbered from 100001 in start order (StartedAt); the SEQUENCE continues
   from one more than the largest number. Gaps can occur (a rolled-back
   transaction uses up a number); the number is an identity, not an order.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 11)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE SEQUENCE dbo.RequestNumbers AS BIGINT START WITH 100001 INCREMENT BY 1 NO CACHE;
GO

ALTER TABLE dbo.WorkflowInstances ADD RequestNumber BIGINT NULL;
GO

WITH Numbered AS (
    SELECT RequestNumber, 100000 + ROW_NUMBER() OVER (ORDER BY StartedAt, Id) AS N
    FROM dbo.WorkflowInstances
)
UPDATE Numbered SET RequestNumber = N;
GO

DECLARE @next BIGINT = (SELECT ISNULL(MAX(RequestNumber), 100000) + 1 FROM dbo.WorkflowInstances);
DECLARE @sql NVARCHAR(200) = N'ALTER SEQUENCE dbo.RequestNumbers RESTART WITH ' + CAST(@next AS NVARCHAR(20));
EXEC (@sql);
GO

ALTER TABLE dbo.WorkflowInstances ALTER COLUMN RequestNumber BIGINT NOT NULL;
GO

ALTER TABLE dbo.WorkflowInstances ADD
    CONSTRAINT DF_WfInstances_RequestNumber DEFAULT (NEXT VALUE FOR dbo.RequestNumbers) FOR RequestNumber,
    CONSTRAINT UQ_WfInstances_RequestNumber UNIQUE (RequestNumber);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (11, N'Request number: WorkflowInstances.RequestNumber');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
