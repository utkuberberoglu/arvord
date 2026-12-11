/* ============================================================================
   Migration 0053: Profile photos - Users.PhotoFileId
   ----------------------------------------------------------------------------
   User decision (2026-10-29): a person's own picture, set and removed only by
   the person on their Profile (web and phone), shown wherever they are - their
   avatar. The picture is a file (Files); the person's row points at it. It is
   read only through a signed link that serves a file while it is someone's
   picture. NULL = no picture (their initials, as before).
   Customer data impact: none (a new, empty column).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 53)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Users ADD PhotoFileId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_PhotoFile FOREIGN KEY (PhotoFileId) REFERENCES dbo.Files (Id);
GO

CREATE INDEX IX_Users_PhotoFile ON dbo.Users (PhotoFileId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (53, N'Profile photos: Users.PhotoFileId');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
