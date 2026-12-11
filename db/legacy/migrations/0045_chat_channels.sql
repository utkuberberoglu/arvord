/* ============================================================================
   Migration 0045: Chat, Phase 1 - channels and messages
   ----------------------------------------------------------------------------
   User decision (2026-10-15; plan approved, the tables in dbo). Channel
   (Channels: public, private, direct message), a person's own state in the
   channel (ChannelMembers: joined or not, read up to where; in a direct message
   the channel's people), message (ChannelMessages: sequence number within the
   channel, soft delete) and the old text of an edited message (ChannelMessageVersions).
   Customer data impact: none (four empty tables).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 45)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* Channel: public (Public; everyone sees it, whoever joins takes it into their sidebar), private (Private; only the
   ones in its list - Assignments: person / position / department) or direct message (Direct; fixed people, in
   ChannelMembers; it has no name). An archived channel is visible but can't be written to. Who opened the channel
   isn't stored: the channel's members manage it. */
CREATE TABLE dbo.Channels (
    Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Channels_Id DEFAULT (NEWSEQUENTIALID()),
    Kind         NVARCHAR(20)     NOT NULL,
    Name         NVARCHAR(80)     NULL,   -- NULL for Direct
    Topic        NVARCHAR(250)    NULL,
    AssignmentId UNIQUEIDENTIFIER NULL,   -- who is in a Private channel (Assignments); NULL for the others
    ArchivedAt   DATETIME2(0)     NULL,   -- NULL = open; filled = archived (visible, can't be written to)
    CreatedAt    DATETIME2(0)     NOT NULL CONSTRAINT DF_Channels_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_Channels PRIMARY KEY (Id),
    CONSTRAINT FK_Channels_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT CK_Channels_Kind CHECK (Kind IN (N'Public', N'Private', N'Direct')),
    CONSTRAINT CK_Channels_Name CHECK ((Kind = N'Direct' AND Name IS NULL) OR (Kind <> N'Direct' AND Name IS NOT NULL)),
    CONSTRAINT CK_Channels_Assignment CHECK ((Kind = N'Private' AND AssignmentId IS NOT NULL) OR (Kind <> N'Private' AND AssignmentId IS NULL))
);
GO

CREATE UNIQUE INDEX UQ_Channels_Name ON dbo.Channels (Name) WHERE Name IS NOT NULL;   -- an archived channel's name stays taken too
GO

/* A person's own state in the channel. In Public the row's existence means "joined" (the row is deleted on leaving);
   in Private access comes from the list, the row is opened on the first read; in Direct the rows are the channel's
   people, written when the channel is opened and never changed. LastReadNumber: the largest message number read (the
   unread count is derived from it). */
CREATE TABLE dbo.ChannelMembers (
    Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMembers_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelId      UNIQUEIDENTIFIER NOT NULL,
    UserId         UNIQUEIDENTIFIER NOT NULL,
    LastReadNumber INT              NOT NULL CONSTRAINT DF_ChanMembers_LastReadNumber DEFAULT (0),
    CreatedAt      DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMembers_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt      DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ChannelMembers PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMembers_Channel FOREIGN KEY (ChannelId) REFERENCES dbo.Channels (Id),
    CONSTRAINT FK_ChanMembers_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT UQ_ChanMembers_User UNIQUE (ChannelId, UserId),
    CONSTRAINT CK_ChanMembers_LastReadNumber CHECK (LastReadNumber >= 0)
);
GO

CREATE INDEX IX_ChanMembers_User ON dbo.ChannelMembers (UserId);   -- "my channels"
GO

/* Message. Number: the order within the channel (the application gives it: the largest + 1 under the channel's lock);
   paging and the unread count come from it. Deleting is soft: the text stays in the row, the screen doesn't show it.
   When a message is edited, the old text is written to ChannelMessageVersions. */
CREATE TABLE dbo.ChannelMessages (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMessages_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelId UNIQUEIDENTIFIER NOT NULL,
    Number    INT              NOT NULL,   -- order within the channel
    ActorId   UNIQUEIDENTIFIER NOT NULL,   -- the writer (Actors)
    Body      NVARCHAR(MAX)    NOT NULL,
    IsDeleted BIT              NOT NULL CONSTRAINT DF_ChanMessages_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMessages_CreatedAt DEFAULT (SYSUTCDATETIME()),   -- sent
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ChannelMessages PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMessages_Channel FOREIGN KEY (ChannelId) REFERENCES dbo.Channels (Id),
    CONSTRAINT FK_ChanMessages_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT UQ_ChanMessages_Number UNIQUE (ChannelId, Number),
    CONSTRAINT CK_ChanMessages_Number CHECK (Number > 0)
);
GO

/* The old text of an edited message: one row per edit (the text before it was changed and the moment it was changed).
   The editor is always the writer, so it isn't stored. Rows are written once and never change. */
CREATE TABLE dbo.ChannelMessageVersions (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMsgVersions_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,
    Body             NVARCHAR(MAX)    NOT NULL,   -- the text before the edit
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMsgVersions_CreatedAt DEFAULT (SYSUTCDATETIME()),   -- the moment the text was changed
    CONSTRAINT PK_ChannelMessageVersions PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMsgVersions_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id)
);
GO

CREATE INDEX IX_ChanMsgVersions_Message ON dbo.ChannelMessageVersions (ChannelMessageId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (45, N'Chat 1: Channels, ChannelMembers, ChannelMessages, ChannelMessageVersions');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
