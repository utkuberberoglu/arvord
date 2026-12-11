/* ============================================================================
   Migration 0055: The assistant's conversation in the chat
   ----------------------------------------------------------------------------
   User decision (2026-10-31): the assistant lives only in the chat, as a
   conversation of its own for each person. Its answers are messages like any
   other, so ChannelMessages.ActorId names it: an actor of a new kind, one row
   with a fixed Id (no person is made up for it). Its conversation is a channel
   of a new kind, without a name, whose one member is the person.
   Customer data impact: none (one new row in Actors; no existing row changes).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 55)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Actors DROP CONSTRAINT CK_Actors_Type;
GO

ALTER TABLE dbo.Actors ADD CONSTRAINT CK_Actors_Type CHECK (ActorType IN (N'User', N'Timer', N'Schedule', N'Assistant'));
GO

INSERT INTO dbo.Actors (Id, ActorType) VALUES ('c0a1e5d2-4b7f-4e36-9a18-2f6d3b7c8e01', N'Assistant');
GO

ALTER TABLE dbo.Channels DROP CONSTRAINT CK_Channels_Kind;
GO

ALTER TABLE dbo.Channels ADD CONSTRAINT CK_Channels_Kind CHECK (Kind IN (N'Public', N'Private', N'Direct', N'Assistant'));
GO

ALTER TABLE dbo.Channels DROP CONSTRAINT CK_Channels_Name;
GO

ALTER TABLE dbo.Channels ADD CONSTRAINT CK_Channels_Name CHECK ((Kind IN (N'Direct', N'Assistant') AND Name IS NULL) OR (Kind NOT IN (N'Direct', N'Assistant') AND Name IS NOT NULL));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (55, N'The assistant in the chat: ActorType Assistant, Channels.Kind Assistant');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
