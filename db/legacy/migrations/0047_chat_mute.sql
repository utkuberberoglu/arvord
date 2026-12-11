/* ============================================================================
   Migration 0047: Chat, Phase 3 - muting
   ----------------------------------------------------------------------------
   User decision (2026-10-15). One column on ChannelMembers: MutedAt (the person
   muted the conversation; NULL = not muted). A muted conversation isn't shown
   bold, sends no notification and isn't counted in the menu badge; the @ badge
   of a message that mentions the person still shows. Online status and the
   retention period (Chat:RetentionDays) aren't written to a table.
   Customer data impact: none (an empty column).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 47)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.ChannelMembers ADD
    MutedAt DATETIME2(0) NULL;   -- muted (NULL = not)
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (47, N'Chat 3: ChannelMembers.MutedAt (muting)');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
