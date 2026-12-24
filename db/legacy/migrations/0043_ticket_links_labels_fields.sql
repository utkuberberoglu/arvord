/* ============================================================================
   Migration 0043: Work tracking, Phase 3 - link, label, time, custom field, watcher
   ----------------------------------------------------------------------------
   User decision (2026-10-13). Links between tickets (TicketLinkTypes,
   ProjectTicketLinks), the project's labels (ProjectLabels, ProjectTicketLabels),
   time spent (ProjectTicketWorklogs) and the estimate, custom fields (TicketFields,
   TicketFieldOptions, ProjectTicketTypeFields, ProjectTicketFieldValues).
   No new table for a ticket's watchers: the shared "who" list
   (ProjectTickets.WatchAssignmentId -> Assignments). WorkflowInstances.ProjectTicketId
   so that a ticket can start a designed process. The tables are created empty;
   the code doesn't use them yet.
   Customer data impact: none (nine empty tables; two empty columns on ProjectTickets,
   one on WorkflowInstances; an index on Assignees - no row changes).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 43)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* Link types (shared definition): how a link reads from both directions. The source ticket shows OutwardName,
   the target ticket shows InwardName (ERP-12 blocks ERP-15; ERP-15 is blocked by ERP-12). */
CREATE TABLE dbo.TicketLinkTypes (
    Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketLinkTypes_Id DEFAULT (NEWSEQUENTIALID()),
    OutwardName NVARCHAR(100)    NOT NULL,   -- from source to target: blocks
    InwardName  NVARCHAR(100)    NOT NULL,   -- from target to source: is blocked by
    IsDeleted   BIT              NOT NULL CONSTRAINT DF_TicketLinkTypes_IsDeleted DEFAULT (0),
    CreatedAt   DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketLinkTypes_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketLinkTypes PRIMARY KEY (Id)
);
GO

CREATE UNIQUE INDEX UQ_TicketLinkTypes_ActiveOutwardName ON dbo.TicketLinkTypes (OutwardName) WHERE IsDeleted = 0;
GO

/* The link between two tickets (the tickets can be from different projects too). The same triple once; a ticket
   doesn't link to itself. The row is written once and never changes (a change = delete + add). */
CREATE TABLE dbo.ProjectTicketLinks (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketLinks_Id DEFAULT (NEWSEQUENTIALID()),
    SourceTicketId   UNIQUEIDENTIFIER NOT NULL,   -- the side that shows OutwardName
    TargetTicketId   UNIQUEIDENTIFIER NOT NULL,   -- the side that shows InwardName
    TicketLinkTypeId UNIQUEIDENTIFIER NOT NULL,
    ActorId          UNIQUEIDENTIFIER NOT NULL,   -- who added it (Actors)
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketLinks_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_ProjectTicketLinks PRIMARY KEY (Id),
    CONSTRAINT FK_ProjTicketLinks_Source FOREIGN KEY (SourceTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketLinks_Target FOREIGN KEY (TargetTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketLinks_Type FOREIGN KEY (TicketLinkTypeId) REFERENCES dbo.TicketLinkTypes (Id),
    CONSTRAINT FK_ProjTicketLinks_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT UQ_ProjTicketLinks_Link UNIQUE (SourceTicketId, TargetTicketId, TicketLinkTypeId),
    CONSTRAINT CK_ProjTicketLinks_NotSelf CHECK (SourceTicketId <> TargetTicketId)
);
GO

CREATE INDEX IX_ProjTicketLinks_Target ON dbo.ProjectTicketLinks (TargetTicketId);   -- "the links coming to this ticket"
GO

/* The project's label list. The name is unique among the project's labels that are not deleted. */
CREATE TABLE dbo.ProjectLabels (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjLabels_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectId UNIQUEIDENTIFIER NOT NULL,
    Name      NVARCHAR(100)    NOT NULL,
    IsDeleted BIT              NOT NULL CONSTRAINT DF_ProjLabels_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjLabels_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectLabels PRIMARY KEY (Id),
    CONSTRAINT FK_ProjLabels_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id)
);
GO

CREATE UNIQUE INDEX UQ_ProjLabels_ActiveName ON dbo.ProjectLabels (ProjectId, Name) WHERE IsDeleted = 0;
GO

/* The labels put on a ticket (ticket <-> label many-to-many). The label must be from the ticket's own project (the
   rule is in code). CreatedAt tells when it was put on; when it is taken off, the row is deleted. */
CREATE TABLE dbo.ProjectTicketLabels (
    ProjectTicketId UNIQUEIDENTIFIER NOT NULL,
    ProjectLabelId  UNIQUEIDENTIFIER NOT NULL,
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketLabels_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_ProjectTicketLabels PRIMARY KEY (ProjectTicketId, ProjectLabelId),
    CONSTRAINT FK_ProjTicketLabels_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketLabels_Label FOREIGN KEY (ProjectLabelId) REFERENCES dbo.ProjectLabels (Id)
);
GO

CREATE INDEX IX_ProjTicketLabels_Label ON dbo.ProjectTicketLabels (ProjectLabelId);   -- "the tickets with this label"
GO

/* Records of time spent on a ticket. The total and the remaining time aren't stored: the sum of Minutes, and its
   difference from EstimateMinutes. */
CREATE TABLE dbo.ProjectTicketWorklogs (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketWorklogs_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectTicketId UNIQUEIDENTIFIER NOT NULL,
    UserId          UNIQUEIDENTIFIER NOT NULL,   -- who worked
    StartedAt       DATETIME2(0)     NOT NULL,   -- the moment the work started
    Minutes         INT              NOT NULL,   -- its duration
    Note            NVARCHAR(1000)   NULL,
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketWorklogs_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt       DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectTicketWorklogs PRIMARY KEY (Id),
    CONSTRAINT FK_ProjTicketWorklogs_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketWorklogs_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_ProjTicketWorklogs_Minutes CHECK (Minutes > 0)
);
GO

CREATE INDEX IX_ProjTicketWorklogs_Ticket ON dbo.ProjectTicketWorklogs (ProjectTicketId);
GO

/* Custom fields (shared definition): fields the administrator adds. DataType tells which column holds the value
   (ProjectTicketFieldValues); a used field's DataType doesn't change (the rule is in code). */
CREATE TABLE dbo.TicketFields (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketFields_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(200)    NOT NULL,
    DataType  NVARCHAR(20)     NOT NULL,   -- Text | Number | Date | Bool | Option | User
    IsDeleted BIT              NOT NULL CONSTRAINT DF_TicketFields_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketFields_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketFields PRIMARY KEY (Id),
    CONSTRAINT CK_TicketFields_DataType CHECK (DataType IN (N'Text', N'Number', N'Date', N'Bool', N'Option', N'User'))
);
GO

CREATE UNIQUE INDEX UQ_TicketFields_ActiveName ON dbo.TicketFields (Name) WHERE IsDeleted = 0;
GO

/* The options of a custom field of type Option. */
CREATE TABLE dbo.TicketFieldOptions (
    Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketFieldOptions_Id DEFAULT (NEWSEQUENTIALID()),
    TicketFieldId UNIQUEIDENTIFIER NOT NULL,
    Name          NVARCHAR(200)    NOT NULL,
    SortOrder     INT              NOT NULL CONSTRAINT DF_TicketFieldOptions_SortOrder DEFAULT (0),
    IsDeleted     BIT              NOT NULL CONSTRAINT DF_TicketFieldOptions_IsDeleted DEFAULT (0),
    CreatedAt     DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketFieldOptions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt     DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketFieldOptions PRIMARY KEY (Id),
    CONSTRAINT FK_TicketFieldOptions_Field FOREIGN KEY (TicketFieldId) REFERENCES dbo.TicketFields (Id),
    CONSTRAINT UQ_TicketFieldOptions_FieldId UNIQUE (TicketFieldId, Id)   -- target of the composite FK (the option is that field's option)
);
GO

CREATE UNIQUE INDEX UQ_TicketFieldOptions_ActiveName ON dbo.TicketFieldOptions (TicketFieldId, Name) WHERE IsDeleted = 0;
GO

/* Which custom fields a ticket type has in a project (required or not, in which order). The type must be enabled in
   that project (composite FK -> ProjectTicketTypes). */
CREATE TABLE dbo.ProjectTicketTypeFields (
    ProjectId     UNIQUEIDENTIFIER NOT NULL,
    TicketTypeId  UNIQUEIDENTIFIER NOT NULL,
    TicketFieldId UNIQUEIDENTIFIER NOT NULL,
    IsRequired    BIT              NOT NULL CONSTRAINT DF_ProjTicketTypeFields_IsRequired DEFAULT (0),
    SortOrder     INT              NOT NULL CONSTRAINT DF_ProjTicketTypeFields_SortOrder DEFAULT (0),
    CreatedAt     DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketTypeFields_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt     DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectTicketTypeFields PRIMARY KEY (ProjectId, TicketTypeId, TicketFieldId),
    CONSTRAINT FK_ProjTicketTypeFields_ProjectType FOREIGN KEY (ProjectId, TicketTypeId) REFERENCES dbo.ProjectTicketTypes (ProjectId, TicketTypeId),
    CONSTRAINT FK_ProjTicketTypeFields_Field FOREIGN KEY (TicketFieldId) REFERENCES dbo.TicketFields (Id)
);
GO

/* A ticket's custom field values: one row per ticket + field (a field has a single value). The value sits in exactly
   one of the typed columns, by the field's DataType (CHECK); which one is filled is checked in code. The option must
   be that field's option (composite FK). A field without a value has no row. */
CREATE TABLE dbo.ProjectTicketFieldValues (
    ProjectTicketId     UNIQUEIDENTIFIER NOT NULL,
    TicketFieldId       UNIQUEIDENTIFIER NOT NULL,
    TextValue           NVARCHAR(MAX)    NULL,
    NumberValue         DECIMAL(19,4)    NULL,
    DateValue           DATETIME2(0)     NULL,
    BoolValue           BIT              NULL,
    TicketFieldOptionId UNIQUEIDENTIFIER NULL,
    UserId              UNIQUEIDENTIFIER NULL,
    UpdatedAt           DATETIME2(0)     NULL,   -- when the value last changed (NULL: never)
    CONSTRAINT PK_ProjectTicketFieldValues PRIMARY KEY (ProjectTicketId, TicketFieldId),
    CONSTRAINT FK_ProjTicketFieldValues_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketFieldValues_Field FOREIGN KEY (TicketFieldId) REFERENCES dbo.TicketFields (Id),
    CONSTRAINT FK_ProjTicketFieldValues_Option FOREIGN KEY (TicketFieldId, TicketFieldOptionId) REFERENCES dbo.TicketFieldOptions (TicketFieldId, Id),
    CONSTRAINT FK_ProjTicketFieldValues_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_ProjTicketFieldValues_OneValue CHECK (
          CASE WHEN TextValue           IS NULL THEN 0 ELSE 1 END
        + CASE WHEN NumberValue         IS NULL THEN 0 ELSE 1 END
        + CASE WHEN DateValue           IS NULL THEN 0 ELSE 1 END
        + CASE WHEN BoolValue           IS NULL THEN 0 ELSE 1 END
        + CASE WHEN TicketFieldOptionId IS NULL THEN 0 ELSE 1 END
        + CASE WHEN UserId              IS NULL THEN 0 ELSE 1 END = 1)
);
GO

/* A ticket's estimate and watchers. The watchers are in the shared "who" list (Assignments / Assignees: person,
   position, department); the list belongs to one ticket, it is deleted when it becomes empty (column NULL = nobody). */
ALTER TABLE dbo.ProjectTickets ADD
    EstimateMinutes   INT              NULL,   -- estimate
    WatchAssignmentId UNIQUEIDENTIFIER NULL;   -- who watches the ticket (assignment); NULL = nobody
GO

ALTER TABLE dbo.ProjectTickets ADD
    CONSTRAINT FK_ProjTickets_WatchAssignment FOREIGN KEY (WatchAssignmentId) REFERENCES dbo.Assignments (Id);
GO

-- "What I watch": the lists where the person has a direct row (position and department rows come from the resolver).
CREATE INDEX IX_Assignees_User ON dbo.Assignees (UserId);
GO

/* A ticket can start a designed process: the process's row points to the ticket that started it (NULL = not from a ticket). */
ALTER TABLE dbo.WorkflowInstances ADD ProjectTicketId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.WorkflowInstances ADD
    CONSTRAINT FK_WfInstances_ProjectTicket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id);
GO

CREATE INDEX IX_WfInstances_ProjectTicket ON dbo.WorkflowInstances (ProjectTicketId);   -- "the processes this ticket started"
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (43, N'Work tracking 3: link, label, time, custom field tables; ProjectTickets estimate and watchers; WorkflowInstances.ProjectTicketId');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
