/* ============================================================================
   Migration 0052: Push notifications - UserDevices
   ----------------------------------------------------------------------------
   User decision (2026-10-28, the mobile app): the phones a person gets push
   notifications on. One row per push token; the app writes it after every
   sign-in and start, sign-out deletes it. Platform: iOS (Apple's APNs) or
   Android (Google's FCM). StampHash: SHA-256 of the person's SecurityStamp when
   written - after "sign out everywhere" or a password change it no longer
   matches and the row stops counting. UpdatedAt: the last time the app wrote
   it. A push carries no content: the phone fetches the text from the server.
   Customer data impact: none (a new, empty table).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 52)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* A person's phones that get push notifications (user decision 2026-10-28, the mobile app): one row per push token,
   written by the app after every sign-in and start (PUT api/Me/Devices), deleted on sign-out. Platform says which
   service carries its pushes: iOS Apple's (APNs), Android Google's (FCM). StampHash: SHA-256 of the person's
   SecurityStamp when it was written - after "sign out everywhere" or a password change the stamp changes and the
   row no longer counts (the sender deletes it). UpdatedAt: the last time the app wrote it; a row not written for
   Auth:RefreshDays is a phone whose session has ended and is deleted too. A push carries no content: the phone
   fetches the text from this server. */
CREATE TABLE dbo.UserDevices (
    Id         UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_UserDevices_Id DEFAULT (NEWSEQUENTIALID()),
    UserId     UNIQUEIDENTIFIER NOT NULL,
    Platform   NVARCHAR(20)     NOT NULL,   -- iOS | Android
    Token      NVARCHAR(400)    NOT NULL,   -- the push token Apple / Google gave the app
    StampHash  NVARCHAR(64)     NOT NULL,   -- SHA-256 (hex) of the person's SecurityStamp when written
    AppVersion NVARCHAR(40)     NULL,       -- the app's version, e.g. 1.0.0+12
    CreatedAt  DATETIME2(0)     NOT NULL CONSTRAINT DF_UserDevices_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt  DATETIME2(0)     NULL,
    CONSTRAINT PK_UserDevices PRIMARY KEY (Id),
    CONSTRAINT FK_UserDevices_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT UQ_UserDevices_Token UNIQUE (Token),
    CONSTRAINT CK_UserDevices_Platform CHECK (Platform IN (N'iOS', N'Android'))
);
GO

CREATE INDEX IX_UserDevices_User ON dbo.UserDevices (UserId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (52, N'Push notifications: UserDevices');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
