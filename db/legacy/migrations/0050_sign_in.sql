/* ============================================================================
   Migration 0050: Sign-in (authentication)
   ----------------------------------------------------------------------------
   User decision (2026-10-27): a person signs in with their work e-mail and
   password; the code is the product's own (no package). Users:
     Username         - removed: the sign-in name is the e-mail (Users.Email, unique).
     PasswordHash     - can be NULL: NULL = no password, the person sets it with
                        an invitation link. Format v1$k1$<rounds>$<salt>$<hash>
                        (PBKDF2-HMAC-SHA512, the pepper key isn't in the
                        database: App_Data/auth.key).
     SecurityStamp    - a random value; when it changes, all of the person's
                        sessions and open links become invalid (password
                        changed, sign out everywhere, person deleted).
     AuthenticatorKey - the two-step sign-in key (encrypted); NULL = off.
     RecoveryCodes    - the hashes of the unused recovery codes.
   SignInEvents: the sign-in log; the lockout is derived from it (not stored). Never changed.
   Customer data impact: the Users.Username values are deleted (the sign-in name
   is now the e-mail; App.Sdk.Tables.User.Username, which process code reads,
   returns the e-mail). Today's password values (empty or a placeholder) become
   NULL: nobody has a password, everyone sets their password with the link the
   administrator gives. Every person gets a random SecurityStamp.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 50)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Users DROP CONSTRAINT UQ_Users_Username;
ALTER TABLE dbo.Users DROP COLUMN Username;
ALTER TABLE dbo.Users ALTER COLUMN PasswordHash NVARCHAR(500) NULL;
ALTER TABLE dbo.Users ADD SecurityStamp    NVARCHAR(100)  NULL,
                          AuthenticatorKey NVARCHAR(200)  NULL,
                          RecoveryCodes    NVARCHAR(2000) NULL;
GO

-- There is no real hash yet: empty and placeholder values become "no password".
UPDATE dbo.Users SET PasswordHash = NULL WHERE PasswordHash IS NOT NULL AND PasswordHash NOT LIKE N'v1$%';
UPDATE dbo.Users SET SecurityStamp = REPLACE(CONVERT(NVARCHAR(36), NEWID()), N'-', N'');
ALTER TABLE dbo.Users ALTER COLUMN SecurityStamp NVARCHAR(100) NOT NULL;
GO

CREATE TABLE dbo.SignInEvents (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_SignInEvents_Id DEFAULT (NEWSEQUENTIALID()),
    UserId    UNIQUEIDENTIFIER NULL,       -- whose; NULL = nobody has this e-mail
    Email     NVARCHAR(256)    NULL,       -- only when the person is unknown: the e-mail typed
    Kind      NVARCHAR(30)     NOT NULL,
    Reason    NVARCHAR(30)     NULL,       -- only for Failed: the reason
    IpAddress NVARCHAR(45)     NULL,
    UserAgent NVARCHAR(400)    NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_SignInEvents_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_SignInEvents PRIMARY KEY (Id),
    CONSTRAINT FK_SignInEvents_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_SignInEvents_Who CHECK ((UserId IS NULL AND Email IS NOT NULL) OR (UserId IS NOT NULL AND Email IS NULL)),
    CONSTRAINT CK_SignInEvents_Kind CHECK (Kind IN (N'SignedIn', N'SignedOut', N'Failed', N'LockedOut', N'Stopped', N'Unlocked',
        N'PasswordSet', N'PasswordChanged', N'PasswordReset', N'TwoFactorChanged', N'TwoFactorFailed', N'SignedOutEverywhere')),
    CONSTRAINT CK_SignInEvents_Reason CHECK ((Kind = N'Failed' AND Reason IN (N'WrongPassword', N'UnknownEmail', N'NoPassword', N'Removed', N'TooMany'))
        OR (Kind <> N'Failed' AND Reason IS NULL))
);
GO

CREATE INDEX IX_SignInEvents_User      ON dbo.SignInEvents (UserId, CreatedAt);
CREATE INDEX IX_SignInEvents_CreatedAt ON dbo.SignInEvents (CreatedAt);
GO

CREATE TRIGGER dbo.TR_SignInEvents_NoUpdate ON dbo.SignInEvents INSTEAD OF UPDATE
AS
    THROW 50001, 'Sign-in events cannot be changed.', 1;
GO

INSERT INTO dbo.SchemaVersions (Version, Name)
VALUES (50, N'Sign-in: Users.SecurityStamp, AuthenticatorKey, RecoveryCodes, PasswordHash NULL; Username removed; SignInEvents');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
