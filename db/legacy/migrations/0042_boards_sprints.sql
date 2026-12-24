/* ============================================================================
   Migration 0042: Work tracking, Phase 2 - board and sprint
   ----------------------------------------------------------------------------
   User decision (2026-10-13). One board per project: its columns
   (ProjectBoardColumns) and the statuses shown in each column
   (ProjectBoardColumnStatuses; a status is in one column in a project). Sprints
   (ProjectSprints; at most one active per project) and a ticket's sprint,
   backlog order and points (three columns on ProjectTickets). The tables are
   created empty; the code doesn't use them yet.
   Customer data impact: none (three empty tables; three empty columns on ProjectTickets).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 42)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* The project's sprints: tickets to be done in a given time. The state isn't stored, it is read from the dates:
   StartedAt empty = future; StartedAt filled, CompletedAt empty = active; both filled = closed. At most one active
   sprint per project. */
CREATE TABLE dbo.ProjectSprints (
    Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjSprints_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectId   UNIQUEIDENTIFIER NOT NULL,
    Name        NVARCHAR(200)    NOT NULL,
    Goal        NVARCHAR(500)    NULL,
    EndDate     DATETIME2(0)     NULL,   -- planned end
    StartedAt   DATETIME2(0)     NULL,   -- NULL = not started
    CompletedAt DATETIME2(0)     NULL,   -- NULL = not closed
    CreatedAt   DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjSprints_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectSprints PRIMARY KEY (Id),
    CONSTRAINT FK_ProjSprints_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id),
    CONSTRAINT UQ_ProjSprints_IdProject UNIQUE (Id, ProjectId),   -- target of the composite FK (a ticket and its sprint are from the same project)
    CONSTRAINT CK_ProjSprints_CompletedStarted CHECK (CompletedAt IS NULL OR StartedAt IS NOT NULL),   -- a closed one must have started
    CONSTRAINT CK_ProjSprints_StartedHasEnd CHECK (StartedAt IS NULL OR EndDate IS NOT NULL),          -- a started one must have a planned end
    CONSTRAINT CK_ProjSprints_CompletedAfterStart CHECK (CompletedAt >= StartedAt)
);
GO

CREATE INDEX IX_ProjSprints_Project ON dbo.ProjectSprints (ProjectId);
CREATE UNIQUE INDEX UQ_ProjSprints_Active ON dbo.ProjectSprints (ProjectId) WHERE StartedAt IS NOT NULL AND CompletedAt IS NULL;
GO

/* A ticket's sprint, backlog order and points. A ticket and its sprint must be from the same project (composite FK). */
ALTER TABLE dbo.ProjectTickets ADD
    ProjectSprintId UNIQUEIDENTIFIER NULL,   -- the sprint it is in; NULL = backlog
    BacklogRank     BIGINT           NULL,   -- backlog order (sparse number)
    StoryPoints     DECIMAL(5,1)     NULL;
GO

ALTER TABLE dbo.ProjectTickets ADD
    CONSTRAINT FK_ProjTickets_Sprint FOREIGN KEY (ProjectSprintId, ProjectId) REFERENCES dbo.ProjectSprints (Id, ProjectId);
GO

CREATE INDEX IX_ProjTickets_Sprint ON dbo.ProjectTickets (ProjectSprintId);   -- "this sprint's tickets"
GO

/* The project's board columns (one board per project; all ticket types in the same columns). */
CREATE TABLE dbo.ProjectBoardColumns (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjBoardColumns_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectId UNIQUEIDENTIFIER NOT NULL,
    Name      NVARCHAR(100)    NOT NULL,
    SortOrder INT              NOT NULL CONSTRAINT DF_ProjBoardColumns_SortOrder DEFAULT (0),   -- order from left to right
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjBoardColumns_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectBoardColumns PRIMARY KEY (Id),
    CONSTRAINT FK_ProjBoardColumns_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id),
    CONSTRAINT UQ_ProjBoardColumns_Name UNIQUE (ProjectId, Name),
    CONSTRAINT UQ_ProjBoardColumns_IdProject UNIQUE (Id, ProjectId)   -- target of the composite FK (the column is the same project's)
);
GO

/* Which status shows in which column. Primary key (project, status): in a project a status falls into one column.
   A card's column = the column the ticket's status is bound to; a ticket in a status bound to no column isn't shown
   on the board. The column must be the same project's (composite FK). */
CREATE TABLE dbo.ProjectBoardColumnStatuses (
    ProjectId            UNIQUEIDENTIFIER NOT NULL,
    TicketStatusId       UNIQUEIDENTIFIER NOT NULL,
    ProjectBoardColumnId UNIQUEIDENTIFIER NOT NULL,   -- the column the status shows in
    CreatedAt            DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjBoardColumnStatuses_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt            DATETIME2(0)     NULL,   -- when the status is moved to another column (NULL: never)
    CONSTRAINT PK_ProjectBoardColumnStatuses PRIMARY KEY (ProjectId, TicketStatusId),
    CONSTRAINT FK_ProjBoardColumnStatuses_Status FOREIGN KEY (TicketStatusId) REFERENCES dbo.TicketStatuses (Id),
    CONSTRAINT FK_ProjBoardColumnStatuses_Column FOREIGN KEY (ProjectBoardColumnId, ProjectId) REFERENCES dbo.ProjectBoardColumns (Id, ProjectId)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (42, N'Work tracking 2: board and sprint - ProjectBoardColumns, ProjectBoardColumnStatuses, ProjectSprints; ProjectTickets sprint, rank, points');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
