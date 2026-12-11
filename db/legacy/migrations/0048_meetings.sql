/* ============================================================================
   Migration 0048: Chat, Phase 4 - meeting
   ----------------------------------------------------------------------------
   User decision (2026-10-15). Two tables:
     Meetings            - one meeting; bound to its card in the channel
                           (ChannelMessageId): the channel, the starter and the
                           start time are read from the card. Id is the room's
                           name in LiveKit. EndedAt filled = ended (it stayed
                           empty after the last person left).
     MeetingParticipants - one row per join: who (ActorId), when they joined,
                           when they left (LeftAt NULL = inside). Once the
                           meeting ends, "who joined" is nowhere else.
   The media server's key and online status aren't written to a table.
   Customer data impact: none (empty tables).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 48)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE dbo.Meetings (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Meetings_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,   -- the meeting's card (the channel, starter and start time come from it)
    EndedAt          DATETIME2(0)     NULL,       -- ended (NULL = ongoing)
    UpdatedAt        DATETIME2(0)     NULL,       -- when the row last changed (NULL: never)
    CONSTRAINT PK_Meetings PRIMARY KEY (Id),
    CONSTRAINT FK_Meetings_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id),
    CONSTRAINT UQ_Meetings_Message UNIQUE (ChannelMessageId)
);
GO

CREATE TABLE dbo.MeetingParticipants (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_MeetingParts_Id DEFAULT (NEWSEQUENTIALID()),
    MeetingId UNIQUEIDENTIFIER NOT NULL,
    ActorId   UNIQUEIDENTIFIER NOT NULL,   -- the participant (Actors; a person's actor is their own Id)
    JoinedAt  DATETIME2(0)     NOT NULL CONSTRAINT DF_MeetingParts_JoinedAt DEFAULT (SYSUTCDATETIME()),
    LeftAt    DATETIME2(0)     NULL,       -- left (NULL = inside)
    UpdatedAt DATETIME2(0)     NULL,       -- when the row last changed (NULL: never)
    CONSTRAINT PK_MeetingParticipants PRIMARY KEY (Id),
    CONSTRAINT FK_MeetingParts_Meeting FOREIGN KEY (MeetingId) REFERENCES dbo.Meetings (Id),
    CONSTRAINT FK_MeetingParts_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT CK_MeetingParts_Left CHECK (LeftAt IS NULL OR LeftAt >= JoinedAt)
);
GO

CREATE INDEX IX_MeetingParts_Meeting ON dbo.MeetingParticipants (MeetingId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (48, N'Chat 4: meetings - Meetings, MeetingParticipants');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
