/* ============================================================================
   Migration 0041: Work tracking, Phase 1 - projects and their tickets (Projects, ProjectTickets)
   ----------------------------------------------------------------------------
   User decision (2026-10-13): Jira-like work tracking is part of the core product.
   The person, position, department, permission, "who" list, actor and file
   structures are used as they are; the workflow (status, transition) is separate
   from the process engine, in its own tables. The names tell ownership:
   everything that belongs to a project is Project... (Projects -> ProjectTickets
   -> ProjectTicketComments), shared definitions independent of a project are
   Ticket... (TicketTypes, TicketStatuses, TicketWorkflows...).
   This phase: 12 tables + Permissions.ProjectId. Board/sprint (Phase 2) and link,
   label, time, custom field (Phase 3) are separate migrations. The tables are
   created empty; the code doesn't use them yet.
   Customer data impact: none (12 empty tables; an empty column is added to
   Permissions, the uniqueness constraint is rebuilt with the same rows - no
   existing row changes).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 41)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* Ticket types (shared definition): Epic, Story, Task, Bug, Sub-task... Kind tells the parent ticket rule:
   a SubTask's parent is a Standard, a Standard's parent is an Epic (the rule is in code; type names are free). */
CREATE TABLE dbo.TicketTypes (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketTypes_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(100)    NOT NULL,
    Kind      NVARCHAR(20)     NOT NULL,   -- Epic | Standard | SubTask
    SortOrder INT              NOT NULL CONSTRAINT DF_TicketTypes_SortOrder DEFAULT (0),
    IsDeleted BIT              NOT NULL CONSTRAINT DF_TicketTypes_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketTypes_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketTypes PRIMARY KEY (Id),
    CONSTRAINT CK_TicketTypes_Kind CHECK (Kind IN (N'Epic', N'Standard', N'SubTask'))
);
GO

/* Priorities (shared definition): Highest, High, Medium, Low, Lowest... SortOrder: most important first. */
CREATE TABLE dbo.TicketPriorities (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketPriorities_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(100)    NOT NULL,
    SortOrder INT              NOT NULL CONSTRAINT DF_TicketPriorities_SortOrder DEFAULT (0),
    IsDeleted BIT              NOT NULL CONSTRAINT DF_TicketPriorities_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketPriorities_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketPriorities PRIMARY KEY (Id)
);
GO

/* Statuses (shared definition): To Do, In Progress, Review, Done... Category is one of three fixed groups;
   "is it finished" is read from it (Done). */
CREATE TABLE dbo.TicketStatuses (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketStatuses_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(100)    NOT NULL,
    Category  NVARCHAR(20)     NOT NULL,   -- ToDo | InProgress | Done
    IsDeleted BIT              NOT NULL CONSTRAINT DF_TicketStatuses_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketStatuses_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketStatuses PRIMARY KEY (Id),
    CONSTRAINT CK_TicketStatuses_Category CHECK (Category IN (N'ToDo', N'InProgress', N'Done'))
);
GO

/* Workflow (shared definition): the path a ticket can follow between statuses. A new ticket opens with InitialStatusId.
   The workflow's statuses aren't stored separately: the initial status + the ends of the transitions. */
CREATE TABLE dbo.TicketWorkflows (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketWorkflows_Id DEFAULT (NEWSEQUENTIALID()),
    Name            NVARCHAR(200)    NOT NULL,
    InitialStatusId UNIQUEIDENTIFIER NOT NULL,   -- a new ticket's first status
    IsDeleted       BIT              NOT NULL CONSTRAINT DF_TicketWorkflows_IsDeleted DEFAULT (0),
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketWorkflows_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt       DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketWorkflows PRIMARY KEY (Id),
    CONSTRAINT FK_TicketWorkflows_InitialStatus FOREIGN KEY (InitialStatusId) REFERENCES dbo.TicketStatuses (Id)
);
GO

-- Definition names are unique among the ones not deleted (a deleted definition's name can be reused).
CREATE UNIQUE INDEX UQ_TicketTypes_ActiveName      ON dbo.TicketTypes (Name)      WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TicketPriorities_ActiveName ON dbo.TicketPriorities (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TicketStatuses_ActiveName   ON dbo.TicketStatuses (Name)   WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TicketWorkflows_ActiveName  ON dbo.TicketWorkflows (Name)  WHERE IsDeleted = 0;
GO

/* The workflow's allowed moves: "from this status you can go to that status, the button says this". A move without
   a row can't be made. FromStatusId NULL = from any status (unique constraints count NULL as one value: one per target). */
CREATE TABLE dbo.TicketWorkflowTransitions (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketWfTransitions_Id DEFAULT (NEWSEQUENTIALID()),
    TicketWorkflowId UNIQUEIDENTIFIER NOT NULL,
    Name             NVARCHAR(100)    NOT NULL,   -- the button text: Start progress, Resolve...
    FromStatusId     UNIQUEIDENTIFIER NULL,       -- NULL = from any status
    ToStatusId       UNIQUEIDENTIFIER NOT NULL,
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketWfTransitions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt        DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_TicketWorkflowTransitions PRIMARY KEY (Id),
    CONSTRAINT FK_TicketWfTransitions_Workflow FOREIGN KEY (TicketWorkflowId) REFERENCES dbo.TicketWorkflows (Id),
    CONSTRAINT FK_TicketWfTransitions_FromStatus FOREIGN KEY (FromStatusId) REFERENCES dbo.TicketStatuses (Id),
    CONSTRAINT FK_TicketWfTransitions_ToStatus FOREIGN KEY (ToStatusId) REFERENCES dbo.TicketStatuses (Id),
    CONSTRAINT UQ_TicketWfTransitions_FromTo UNIQUE (TicketWorkflowId, FromStatusId, ToStatusId),
    CONSTRAINT UQ_TicketWfTransitions_FromName UNIQUE (TicketWorkflowId, FromStatusId, Name),
    CONSTRAINT CK_TicketWfTransitions_NoSelfLoop CHECK (FromStatusId <> ToStatusId)
);
GO

/* Project: the container that collects tickets. Code is the start of the tickets' key (the ERP in ERP-12); a deleted
   project's code isn't given again either (so old tickets' keys don't get mixed up), which is why it is unique without a filter. */
CREATE TABLE dbo.Projects (
    Id         UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Projects_Id DEFAULT (NEWSEQUENTIALID()),
    Code       NVARCHAR(10)     NOT NULL,
    Name       NVARCHAR(200)    NOT NULL,
    LeadUserId UNIQUEIDENTIFIER NOT NULL,   -- the project lead
    IsDeleted  BIT              NOT NULL CONSTRAINT DF_Projects_IsDeleted DEFAULT (0),
    CreatedAt  DATETIME2(0)     NOT NULL CONSTRAINT DF_Projects_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt  DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_Projects PRIMARY KEY (Id),
    CONSTRAINT UQ_Projects_Code UNIQUE (Code),
    CONSTRAINT FK_Projects_LeadUser FOREIGN KEY (LeadUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_Projects_Code CHECK (Code NOT LIKE N'%-%')   -- the key is read as Code-Number
);
GO

CREATE UNIQUE INDEX UQ_Projects_ActiveName ON dbo.Projects (Name) WHERE IsDeleted = 0;
GO

/* The ticket types a project uses and each type's workflow in that project. A ticket's workflow is read from here
   (ProjectTickets has no workflow column). */
CREATE TABLE dbo.ProjectTicketTypes (
    ProjectId        UNIQUEIDENTIFIER NOT NULL,
    TicketTypeId     UNIQUEIDENTIFIER NOT NULL,
    TicketWorkflowId UNIQUEIDENTIFIER NOT NULL,   -- this type's workflow in this project
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketTypes_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt        DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectTicketTypes PRIMARY KEY (ProjectId, TicketTypeId),
    CONSTRAINT FK_ProjTicketTypes_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id),
    CONSTRAINT FK_ProjTicketTypes_Type FOREIGN KEY (TicketTypeId) REFERENCES dbo.TicketTypes (Id),
    CONSTRAINT FK_ProjTicketTypes_Workflow FOREIGN KEY (TicketWorkflowId) REFERENCES dbo.TicketWorkflows (Id)
);
GO

/* The project's tickets: the central table of work tracking. Every ticket belongs to one project (ProjectId). The key
   text isn't stored: Projects.Code + Number (ERP-12). A ticket's status is only here (TicketStatusId).
   The ticket's type must be enabled in its project (composite FK -> ProjectTicketTypes). "Who has the ticket" is
   OwnerUserId (Assignee on screen); who can move it is a permission, not a column. */
CREATE TABLE dbo.ProjectTickets (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTickets_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectId        UNIQUEIDENTIFIER NOT NULL,   -- the ticket's project
    Number           INT              NOT NULL,   -- number within the project: the 12 in ERP-12
    TicketTypeId     UNIQUEIDENTIFIER NOT NULL,
    TicketPriorityId UNIQUEIDENTIFIER NULL,       -- NULL = no priority given
    TicketStatusId   UNIQUEIDENTIFIER NOT NULL,   -- the ticket's status
    Title            NVARCHAR(255)    NOT NULL,
    Description      NVARCHAR(MAX)    NULL,
    ParentTicketId   UNIQUEIDENTIFIER NULL,       -- parent ticket (epic / parent ticket); NULL = no parent
    DueDate          DATETIME2(0)     NULL,
    ReporterUserId   UNIQUEIDENTIFIER NOT NULL,   -- who opened it
    OwnerUserId      UNIQUEIDENTIFIER NULL,       -- who has the ticket (Assignee on screen); NULL = nobody
    IsDeleted        BIT              NOT NULL CONSTRAINT DF_ProjTickets_IsDeleted DEFAULT (0),
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTickets_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt        DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectTickets PRIMARY KEY (Id),
    CONSTRAINT UQ_ProjTickets_Number UNIQUE (ProjectId, Number),
    CONSTRAINT FK_ProjTickets_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id),
    CONSTRAINT FK_ProjTickets_Type FOREIGN KEY (TicketTypeId) REFERENCES dbo.TicketTypes (Id),
    CONSTRAINT FK_ProjTickets_ProjectType FOREIGN KEY (ProjectId, TicketTypeId) REFERENCES dbo.ProjectTicketTypes (ProjectId, TicketTypeId),
    CONSTRAINT FK_ProjTickets_Priority FOREIGN KEY (TicketPriorityId) REFERENCES dbo.TicketPriorities (Id),
    CONSTRAINT FK_ProjTickets_Status FOREIGN KEY (TicketStatusId) REFERENCES dbo.TicketStatuses (Id),
    CONSTRAINT FK_ProjTickets_Parent FOREIGN KEY (ParentTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTickets_Reporter FOREIGN KEY (ReporterUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_ProjTickets_Owner FOREIGN KEY (OwnerUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_ProjTickets_Number CHECK (Number > 0),
    CONSTRAINT CK_ProjTickets_NotOwnParent CHECK (ParentTicketId <> Id)
);
GO

CREATE INDEX IX_ProjTickets_Parent ON dbo.ProjectTickets (ParentTicketId);   -- "this ticket's sub-tickets"
CREATE INDEX IX_ProjTickets_Owner  ON dbo.ProjectTickets (OwnerUserId);      -- "the tickets I have"
GO

/* A ticket's comments. The writer is ActorId (Actors; for a person the same GUID as Users.Id). */
CREATE TABLE dbo.ProjectTicketComments (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketComments_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectTicketId UNIQUEIDENTIFIER NOT NULL,
    ActorId         UNIQUEIDENTIFIER NOT NULL,   -- the writer (Actors)
    Body            NVARCHAR(MAX)    NOT NULL,
    IsDeleted       BIT              NOT NULL CONSTRAINT DF_ProjTicketComments_IsDeleted DEFAULT (0),
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketComments_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt       DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectTicketComments PRIMARY KEY (Id),
    CONSTRAINT FK_ProjTicketComments_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketComments_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id)
);
GO

CREATE INDEX IX_ProjTicketComments_Ticket ON dbo.ProjectTicketComments (ProjectTicketId);
GO

/* A ticket's attachments: links a file in the existing Files table to the ticket (its information is in Files, its
   content in the file store). A file belongs to one ticket (primary key FileId). The uploader and the time are read from Files. */
CREATE TABLE dbo.ProjectTicketFiles (
    FileId          UNIQUEIDENTIFIER NOT NULL,   -- the file (Files)
    ProjectTicketId UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT PK_ProjectTicketFiles PRIMARY KEY (FileId),
    CONSTRAINT FK_ProjTicketFiles_File FOREIGN KEY (FileId) REFERENCES dbo.Files (Id),
    CONSTRAINT FK_ProjTicketFiles_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id)
);
GO

CREATE INDEX IX_ProjTicketFiles_Ticket ON dbo.ProjectTicketFiles (ProjectTicketId);
GO

/* A ticket's history: one save = one row (who, when, which change of the ticket it is). Only the value that went OLD
   is kept: if the status changed, the status left is here, typed (OldStatusId), the previous value of the other fields
   is in ProjectTicketChangeItems. The new value isn't written: it is the old value of the next change, or if there is no
   next one, the ticket's current value. Opening a ticket isn't a change (ProjectTickets.CreatedAt, ReporterUserId).
   Rows are written once and never change. */
CREATE TABLE dbo.ProjectTicketChanges (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketChanges_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectTicketId UNIQUEIDENTIFIER NOT NULL,
    Number          INT              NOT NULL,   -- which change of the ticket it is (order)
    ActorId         UNIQUEIDENTIFIER NOT NULL,   -- who made it (Actors)
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketChanges_CreatedAt DEFAULT (SYSUTCDATETIME()),
    OldStatusId     UNIQUEIDENTIFIER NULL,       -- the status left; NULL = the status didn't change
    CONSTRAINT PK_ProjectTicketChanges PRIMARY KEY (Id),
    CONSTRAINT UQ_ProjTicketChanges_Number UNIQUE (ProjectTicketId, Number),
    CONSTRAINT FK_ProjTicketChanges_Ticket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id),
    CONSTRAINT FK_ProjTicketChanges_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT FK_ProjTicketChanges_OldStatus FOREIGN KEY (OldStatusId) REFERENCES dbo.TicketStatuses (Id),
    CONSTRAINT CK_ProjTicketChanges_Number CHECK (Number > 0)
);
GO

/* The fields other than the status that changed in a change: one row per field, with its value before the change. */
CREATE TABLE dbo.ProjectTicketChangeItems (
    ProjectTicketChangeId UNIQUEIDENTIFIER NOT NULL,
    Field                 NVARCHAR(50)     NOT NULL,   -- the changed column's name (for a custom field, the field's Id)
    OldValue              NVARCHAR(MAX)    NULL,       -- the value before the change
    CONSTRAINT PK_ProjectTicketChangeItems PRIMARY KEY (ProjectTicketChangeId, Field),
    CONSTRAINT FK_ProjTicketChangeItems_Change FOREIGN KEY (ProjectTicketChangeId) REFERENCES dbo.ProjectTicketChanges (Id)
);
GO

/* Permissions get a project scope: a rule is general (both columns NULL), a process's own rule (TemplateWorkflowId) or
   a project's own rule (ProjectId); both can't be filled together. Uniqueness is rebuilt with three columns
   (the old name UQ_Permissions_CodeProcess). */
ALTER TABLE dbo.Permissions DROP CONSTRAINT UQ_Permissions_CodeProcess;
ALTER TABLE dbo.Permissions ADD ProjectId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.Permissions ADD
    CONSTRAINT UQ_Permissions_CodeScope UNIQUE (Code, TemplateWorkflowId, ProjectId),
    CONSTRAINT CK_Permissions_OneScope CHECK (TemplateWorkflowId IS NULL OR ProjectId IS NULL),
    CONSTRAINT FK_Permissions_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id) ON DELETE CASCADE;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (41, N'Work tracking 1: Projects, ProjectTickets and around them, Ticket definitions; Permissions.ProjectId');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
