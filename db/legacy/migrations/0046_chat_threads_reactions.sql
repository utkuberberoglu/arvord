/* ============================================================================
   Migration 0046: Chat, Phase 2 - reply thread, pinning, reaction, attachment, mention, search
   ----------------------------------------------------------------------------
   User decision (2026-10-15). Three columns on ChannelMessages: ParentMessageId
   (the root of the reply thread; one level), PinnedAt (pinned; who pinned it
   isn't kept), SearchText (the searched text; the same rule as the process
   search, normalized). Three new tables: ChannelMessageReactions (reaction),
   ChannelMessageFiles (attachment; a file belongs to one message),
   ChannelMessageMentions (the people the message mentions: derived from the
   text, stored so that "messages that mention me" and the @ count are found
   without scanning the text).
   The full-text index (ChannelMessages.SearchText) is created if the full-text
   component is installed; otherwise it is skipped with a warning and message
   search stays off (like 0013). When the component is installed later, this
   script is run again.
   Customer data impact: none (empty columns and tables).
   The tables in one transaction; the full-text step outside the transaction
   (full-text DDL doesn't run inside a transaction), and it checks itself on every run.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 46)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.ChannelMessages ADD
    ParentMessageId UNIQUEIDENTIFIER NULL,   -- the root of the reply thread; NULL = the channel's main stream
    PinnedAt        DATETIME2(0)     NULL,   -- pinned (NULL = not)
    SearchText      NVARCHAR(MAX)    NULL;   -- the searched text (normalized); the full-text index is on it
GO

ALTER TABLE dbo.ChannelMessages ADD
    CONSTRAINT FK_ChanMessages_Parent FOREIGN KEY (ParentMessageId) REFERENCES dbo.ChannelMessages (Id);
GO

CREATE INDEX IX_ChanMessages_Parent ON dbo.ChannelMessages (ParentMessageId) WHERE ParentMessageId IS NOT NULL;
GO

/* A reaction given to a message: one row per person per emoji; when it is taken back, the row is deleted. The emoji
   is compared binary (BIN2): under the default collations different emojis can count as equal to each other. */
CREATE TABLE dbo.ChannelMessageReactions (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMsgReactions_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,
    UserId           UNIQUEIDENTIFIER NOT NULL,
    Emoji            NVARCHAR(32)     COLLATE Latin1_General_BIN2 NOT NULL,
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMsgReactions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_ChannelMessageReactions PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMsgReactions_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id),
    CONSTRAINT FK_ChanMsgReactions_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT UQ_ChanMsgReactions_Emoji UNIQUE (ChannelMessageId, UserId, Emoji)
);
GO

/* A message's attachments: a file belongs to one message (like ProjectTicketFiles). Who uploaded it and when: on the file itself. */
CREATE TABLE dbo.ChannelMessageFiles (
    FileId           UNIQUEIDENTIFIER NOT NULL,   -- the file (Files)
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT PK_ChannelMessageFiles PRIMARY KEY (FileId),
    CONSTRAINT FK_ChanMsgFiles_File FOREIGN KEY (FileId) REFERENCES dbo.Files (Id),
    CONSTRAINT FK_ChanMsgFiles_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id)
);
GO

CREATE INDEX IX_ChanMsgFiles_Message ON dbo.ChannelMessageFiles (ChannelMessageId);
GO

/* The people a message mentions (@person): derived from the text, built when it is written and when it is edited;
   stored so that "messages that mention me" and the @ count in the sidebar are found without scanning the text. */
CREATE TABLE dbo.ChannelMessageMentions (
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,
    UserId           UNIQUEIDENTIFIER NOT NULL,   -- the mentioned person
    CONSTRAINT PK_ChannelMessageMentions PRIMARY KEY (ChannelMessageId, UserId),
    CONSTRAINT FK_ChanMsgMentions_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id),
    CONSTRAINT FK_ChanMsgMentions_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
);
GO

CREATE INDEX IX_ChanMsgMentions_User ON dbo.ChannelMessageMentions (UserId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (46, N'Chat 2: reply threads, pinning, search text; ChannelMessageReactions, ChannelMessageFiles, ChannelMessageMentions');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO

/* Message search: full text on SearchText (the same catalog as the process search). It checks itself on every run. */
IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'BpmSearch')
        EXEC (N'CREATE FULLTEXT CATALOG BpmSearch WITH ACCENT_SENSITIVITY = OFF');
    IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.ChannelMessages'))
        EXEC (N'CREATE FULLTEXT INDEX ON dbo.ChannelMessages (SearchText LANGUAGE 1055) KEY INDEX PK_ChannelMessages ON BpmSearch WITH CHANGE_TRACKING AUTO');
END
ELSE
    PRINT N'WARNING: Full-Text Search is not installed on this server; message search stays off. Install the component and run this script again.';
GO
