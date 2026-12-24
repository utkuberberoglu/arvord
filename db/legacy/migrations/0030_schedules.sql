/* ============================================================================
   Migration 0030: Scheduled start (TemplateWorkflowSchedules)
   ----------------------------------------------------------------------------
   User decision (2026-10-07): starting a process by itself at given times (once,
   every day, every week, every month), on someone's behalf. A schedule is an
   actor: Schedule is added to Actors.ActorType, the schedule's Id is the same as
   Actors.Id. It is bound to the Start step's action (the process and the step
   are derived from it). The last run isn't stored (it is this actor's latest
   action record), the next one is calculated.
   Customer data impact: none (a new table, a new CHECK value).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 30)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Actors DROP CONSTRAINT CK_Actors_Type;
ALTER TABLE dbo.Actors ADD CONSTRAINT CK_Actors_Type CHECK (ActorType IN (N'User', N'Timer', N'Schedule'));
GO

CREATE TABLE dbo.TemplateWorkflowSchedules (
    Id                           UNIQUEIDENTIFIER NOT NULL,   -- also Actors.Id ("who did it" in the processes it starts)
    TemplateWorkflowStepActionId UNIQUEIDENTIFIER NOT NULL,   -- the Start step's action ("Send"); the process and the step derive from it
    OnBehalfOfUserId             UNIQUEIDENTIFIER NOT NULL,   -- on whose behalf it starts (the process's initiator)
    [Repeat]                     NVARCHAR(20)     NOT NULL,   -- Once | Daily | Weekly | Monthly
    StartsAt                     DATETIME2(0)     NOT NULL,   -- first run (UTC); the time, weekday and day of month come from here
    Problem                      NVARCHAR(400)    NULL,       -- the reason if it couldn't start; when filled it stops ("Try again" clears it)
    CreatedAt                    DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfSchedules_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowSchedules PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfSchedules_Actor FOREIGN KEY (Id) REFERENCES dbo.Actors (Id),
    CONSTRAINT FK_TplWfSchedules_Action FOREIGN KEY (TemplateWorkflowStepActionId) REFERENCES dbo.TemplateWorkflowStepActions (Id),
    CONSTRAINT FK_TplWfSchedules_User FOREIGN KEY (OnBehalfOfUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_TplWfSchedules_Repeat CHECK ([Repeat] IN (N'Once', N'Daily', N'Weekly', N'Monthly'))
);
GO

CREATE INDEX IX_TplWfSchedules_Action ON dbo.TemplateWorkflowSchedules (TemplateWorkflowStepActionId);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (30, N'Scheduled starts: TemplateWorkflowSchedules; Actors.ActorType Schedule');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
