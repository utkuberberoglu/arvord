/* ============================================================================
   Migration 0049: Work tracking notifications
   ----------------------------------------------------------------------------
   User decision (2026-10-27): the person a ticket is assigned to, the person
   mentioned in a ticket and the person whose ticket gets a comment receive a
   notification; live (browser) and inbox (Notifications). No notification row
   is stored: the assignment is derived from the ticket's history, the comment
   from the comment's row, the mention from the table below. Two tables:
     ProjectTicketMentions - the people mentioned in a ticket: built from the
                             <@Id>s in the text of the description or of a
                             comment, when it is written and when it is edited.
                             Who mentioned and when is read from the comment or
                             from the record that changed the description (both
                             NULL = in the description when the ticket was opened).
     NotificationReads     - the moment the person last opened the inbox; the
                             later ones are unread. No UpdatedAt: the only changing value is ReadAt.
   Customer data impact: none (empty tables; mentions in old comments aren't
   written - there was no @ picker then).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 49)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.ProjectTicketMentions (
    Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketMentions_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectTicketId        UNIQUEIDENTIFIER NOT NULL,
    ProjectTicketCommentId UNIQUEIDENTIFIER NULL,       -- in a comment; NULL = in the description
    ProjectTicketChangeId  UNIQUEIDENTIFIER NULL,       -- entered the description with this change; NULL = when the ticket was opened
    UserId                 UNIQUEIDENTIFIER NOT NULL,   -- the mentioned person
    CONSTRAINT PK_ProjectTicketMentions PRIMARY KEY (Id),
    CONSTRAINT FK_ProjTicketMentions_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketMentions_Comment FOREIGN KEY (ProjectTicketCommentId) REFERENCES dbo.ProjectTicketComments (Id),
    CONSTRAINT FK_ProjTicketMentions_Change FOREIGN KEY (ProjectTicketChangeId) REFERENCES dbo.ProjectTicketChanges (Id),
    CONSTRAINT FK_ProjTicketMentions_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_ProjTicketMentions_Place CHECK (ProjectTicketCommentId IS NULL OR ProjectTicketChangeId IS NULL)
);
GO

CREATE INDEX IX_ProjTicketMentions_User ON dbo.ProjectTicketMentions (UserId);
GO

CREATE TABLE dbo.NotificationReads (
    UserId UNIQUEIDENTIFIER NOT NULL,
    ReadAt DATETIME2(0)     NOT NULL,   -- the moment they last opened the inbox
    CONSTRAINT PK_NotificationReads PRIMARY KEY (UserId),
    CONSTRAINT FK_NotificationReads_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (49, N'Work tracking notifications: ProjectTicketMentions, NotificationReads');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
