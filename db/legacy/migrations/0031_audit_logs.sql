/* ============================================================================
   Migration 0031: Audit log (AuditLogs)
   ----------------------------------------------------------------------------
   User decision (2026-10-07): administration changes (process design,
   permissions, organization, delegation) are recorded: who changed what, and when.
   Customer data impact: none (a new table; logging starts after this version).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 31)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* Audit log (user decision 2026-10-07): every administration change - process design, permissions,
   organization, delegation - who, when, which row, what happened, what each column was and what it became.
   The single place that saves to the database (AuditDbContextInterceptor) writes it in the same save: if the
   change is rolled back, its log is rolled back too. Running processes aren't here (WorkflowStepActions is
   already a record). The rows written in one save have the same CreatedAt (one operation = the same moment). */
CREATE TABLE dbo.AuditLogs (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_AuditLogs_Id DEFAULT (NEWSEQUENTIALID()),
    ActorId   UNIQUEIDENTIFIER NOT NULL,   -- who made the change (Actors; a person)
    CreatedAt DATETIME2(3)     NOT NULL,   -- one save = the same moment
    TableName NVARCHAR(128)    NOT NULL,   -- the changed table (dbo)
    RowId     UNIQUEIDENTIFIER NOT NULL,   -- the Id of the changed row
    Operation NVARCHAR(10)     NOT NULL,   -- Added | Modified | Deleted
    Changes   NVARCHAR(MAX)    NULL,       -- {"Column": [old, new]}; old is null when added, new is null when deleted
    CONSTRAINT PK_AuditLogs PRIMARY KEY (Id),
    CONSTRAINT FK_AuditLogs_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT CK_AuditLogs_Operation CHECK (Operation IN (N'Added', N'Modified', N'Deleted')),
    CONSTRAINT CK_AuditLogs_Changes CHECK (Changes IS NULL OR ISJSON(Changes) = 1)
);
GO

CREATE INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs (CreatedAt);       -- newest first
CREATE INDEX IX_AuditLogs_Actor     ON dbo.AuditLogs (ActorId);         -- what this person did
CREATE INDEX IX_AuditLogs_Row       ON dbo.AuditLogs (TableName, RowId); -- this record's history
GO

-- Entries are never changed (deletion only when the retention period ends: Audit:RetentionDays).
CREATE TRIGGER dbo.TR_AuditLogs_NoUpdate ON dbo.AuditLogs INSTEAD OF UPDATE
AS
    THROW 50001, 'Audit log entries cannot be changed.', 1;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (31, N'Audit log: AuditLogs');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
