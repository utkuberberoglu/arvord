/* ============================================================================
   Migration 0051: A person's status (Availability)
   ----------------------------------------------------------------------------
   User decision (2026-10-28): a person picks their status themselves -
   Available, Busy (not available), Away - and the choice persists.
   Users.Availability: Busy or Away; NULL = Available (the default, not written
   separately). The status shown on screen isn't stored: Offline if there is no
   live connection; otherwise the choice, and without a choice Away after 10
   minutes idle (Chat:AwayMinutes), otherwise Available. Busy is only shown;
   notifications continue.
   Customer data impact: none (an empty column; everyone is Available).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 51)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Users ADD Availability NVARCHAR(20) NULL
    CONSTRAINT CK_Users_Availability CHECK (Availability IN (N'Busy', N'Away'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (51, N'Status: Users.Availability (Busy, Away; NULL = Available)');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
