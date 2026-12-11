/* ============================================================================
   BPM Database Schema - SQL Server (T-SQL)
   ----------------------------------------------------------------------------
   Layers:
     1) Organization  : Departments, Positions, Actors, Users
     2) Authorization : Permissions (who: Assignments / Assignees)
     3) Design        : TemplateWorkflows, TemplateWorkflowSteps,
                        TemplateWorkflowStepActions, TemplateWorkflowTransitions,
                        TemplateWorkflowFields, TemplateWorkflowStepFields
     4) Runtime       : WorkflowInstances, WorkflowSteps, WorkflowStepActions
     5) Support       : Delegations, AuditLogs, SignInEvents, UserDevices, SchemaVersions
     6) Work tracking : Projects, ProjectTickets (+ Comments, Files, Changes),
                        Ticket definitions (type, priority, status, flow, transition)

   This file is the source of a fresh install; existing databases are upgraded
   with db/migrations. When this file changes, the same change is also written
   as a new migration and added to the SchemaVersions list at the end.

   Core rules:
     - All primary keys are UNIQUEIDENTIFIER. Default NEWSEQUENTIALID():
       unlike NEWID() it generates sequential, not random, values and does not
       fragment the clustered index. The application layer can generate its own
       GUID and send it (the columns are not IDENTITY, only DEFAULT).
     - Template tables hold the flow skeleton (the design); Instance/Step
       tables hold the real work. User actions are written only to the runtime
       tables; the Template tables don't change.
     - Running work moves on with the template's current design. Each submitted
       request, however, runs and finishes with the version it started on
       (TemplateWorkflowVersions); each submitted step keeps its own values
       (WorkflowSteps.FieldValues): a finished step opens later exactly as it was.
     - The flow between steps is set by TemplateWorkflowTransitions:
       "if approved go to X, if rejected go to Y" is data; if a condition is
       needed, a C# method (App.Processes) bound to the transition's GUID decides.
   ============================================================================ */

-- Every session that writes to filtered indexes (UQ_*_ActiveName) needs QUOTED_IDENTIFIER ON;
-- the sqlcmd default is OFF, so it is turned on here (application connections are already ON).
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   1) ORGANIZATION
   ============================================================================ */

CREATE TABLE dbo.Departments (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Departments_Id DEFAULT (NEWSEQUENTIALID()),
    Name               NVARCHAR(200)    NOT NULL,
    ParentDepartmentId UNIQUEIDENTIFIER NULL,       -- department hierarchy; if not the root, NULL = not in the chart
    ManagerUserId      UNIQUEIDENTIFIER NULL,       -- FK below with ALTER (circular relation with Users)
    IsRoot             BIT              NOT NULL CONSTRAINT DF_Departments_IsRoot DEFAULT (0),  -- the chart's single root
    IsDeleted          BIT              NOT NULL CONSTRAINT DF_Departments_IsDeleted DEFAULT (0),
    CreatedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_Departments_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt          DATETIME2(0)     NULL,
    CONSTRAINT PK_Departments PRIMARY KEY (Id),
    CONSTRAINT FK_Departments_Parent FOREIGN KEY (ParentDepartmentId) REFERENCES dbo.Departments (Id),
    CONSTRAINT CK_Departments_RootHasNoParent CHECK (IsRoot = 0 OR ParentDepartmentId IS NULL)
);
GO

CREATE TABLE dbo.Positions (
    Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Positions_Id DEFAULT (NEWSEQUENTIALID()),
    Name              NVARCHAR(200)    NOT NULL,
    DepartmentId      UNIQUEIDENTIFIER NULL,        -- the position belongs to a department; NULL = not in the chart
    ManagerPositionId UNIQUEIDENTIFIER NULL,        -- not every position has to have a manager
    IsDeleted         BIT              NOT NULL CONSTRAINT DF_Positions_IsDeleted DEFAULT (0),
    CreatedAt         DATETIME2(0)     NOT NULL CONSTRAINT DF_Positions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt         DATETIME2(0)     NULL,
    CONSTRAINT PK_Positions PRIMARY KEY (Id),
    CONSTRAINT FK_Positions_Department FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments (Id),
    CONSTRAINT FK_Positions_ManagerPosition FOREIGN KEY (ManagerPositionId) REFERENCES dbo.Positions (Id)
);
GO

/* Action takers: everything that can take an action, once (a person, the step timer; later an external system,
   a scheduled start). WorkflowStepActions.ActorId points here and is always filled. A person's row has the
   same GUID as Users.Id; the name and the other details stay in its own table. The table grows with actors,
   not with actions. The timer is a single row (which timer it is derives from the step); each scheduled
   start is its own row (TemplateWorkflowSchedules.Id); the assistant is a single row with a fixed Id
   (Actor.AssistantId), the writer of its answers in the chat. */
CREATE TABLE dbo.Actors (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Actors_Id DEFAULT (NEWSEQUENTIALID()),
    ActorType NVARCHAR(20)     NOT NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_Actors_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Actors PRIMARY KEY (Id),
    CONSTRAINT CK_Actors_Type CHECK (ActorType IN (N'User', N'Timer', N'Schedule', N'Assistant'))
);
GO

CREATE UNIQUE INDEX UQ_Actors_OneTimer ON dbo.Actors (ActorType) WHERE ActorType = N'Timer';
GO

INSERT INTO dbo.Actors (ActorType) VALUES (N'Timer');
GO

INSERT INTO dbo.Actors (Id, ActorType) VALUES ('c0a1e5d2-4b7f-4e36-9a18-2f6d3b7c8e01', N'Assistant');
GO

-- A person's number comes from Actors (first a User row in Actors, then Users with the same Id).
CREATE TABLE dbo.Users (
    Id           UNIQUEIDENTIFIER NOT NULL,
    Email        NVARCHAR(256)    NOT NULL,         -- sign-in name
    PasswordHash NVARCHAR(500)    NULL,             -- PBKDF2 + pepper (v1$k1$rounds$salt$hash); NULL = no password (invitation pending)
    SecurityStamp NVARCHAR(100)   NOT NULL,         -- when it changes, all of this person's sessions and links end
    AuthenticatorKey NVARCHAR(200) NULL,            -- the two-step sign-in key, encrypted; NULL = off
    RecoveryCodes NVARCHAR(2000)  NULL,             -- hashes of the unused recovery codes
    Availability NVARCHAR(20)     NULL,             -- the status the person chose: Busy, Away; NULL = Available
    FirstName    NVARCHAR(100)    NOT NULL,
    LastName     NVARCHAR(100)    NOT NULL,
    PositionId   UNIQUEIDENTIFIER NULL,             -- the department derives from the position (Positions.DepartmentId)
    IsDeleted    BIT              NOT NULL CONSTRAINT DF_Users_IsDeleted DEFAULT (0),
    CreatedAt    DATETIME2(0)     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(0)     NULL,
    PhotoFileId  UNIQUEIDENTIFIER NULL,             -- the person's own picture (Files; FK after Files); NULL = their initials
    CONSTRAINT PK_Users PRIMARY KEY (Id),
    CONSTRAINT FK_Users_Actor FOREIGN KEY (Id) REFERENCES dbo.Actors (Id),
    CONSTRAINT UQ_Users_Email UNIQUE (Email),
    CONSTRAINT CK_Users_Availability CHECK (Availability IN (N'Busy', N'Away')),
    CONSTRAINT FK_Users_Position FOREIGN KEY (PositionId) REFERENCES dbo.Positions (Id)
);
GO

-- Circular relation: Departments.ManagerUserId -> Users
ALTER TABLE dbo.Departments
    ADD CONSTRAINT FK_Departments_ManagerUser FOREIGN KEY (ManagerUserId) REFERENCES dbo.Users (Id);
GO

CREATE INDEX IX_Users_PositionId ON dbo.Users (PositionId);
CREATE INDEX IX_Positions_DepartmentId ON dbo.Positions (DepartmentId);
GO

-- Active department and position names are unique (the collation is case-insensitive).
-- Deletion = soft delete (IsDeleted = 1); the name of a deleted row can be reused, so
-- not a UNIQUE constraint but a filtered unique index. A filtered index needs QUOTED_IDENTIFIER ON.
CREATE UNIQUE INDEX UQ_Departments_ActiveName ON dbo.Departments (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_Positions_ActiveName   ON dbo.Positions (Name)   WHERE IsDeleted = 0;

-- The single root of the organization chart (like General Management). "Is it in the chart" is not stored,
-- it is derived: a department is in the chart if it is the root or has a parent department, a position if
-- it has a department, a person if they have a position.
CREATE UNIQUE INDEX UQ_Departments_Root ON dbo.Departments (IsRoot) WHERE IsRoot = 1;
GO

/* ============================================================================
   2) AUTHORIZATION
   A Permissions row is a RULE: a code + an optional scope - a process
   (TemplateWorkflowId) or a project (ProjectId; work tracking). Both NULL =
   general rule; both cannot be filled together. Who has it is in the rule's
   assignment (AssignmentId -> Assignments/Assignees; NULL = nobody): person,
   position or department rows; IsExcluded = 1 takes the permission away from
   that row's people and always wins. If the process has no rule of its own, the general rule applies.
   Effective permission resolution (in the application layer, PermissionResolver): admin has
   every permission; the others are those on the list and not excluded.
   Admin = the person sitting in the position (Administrator) given the 'admin' rule;
   the setup script creates the position (db/setup-first-admin.sql).
   ============================================================================ */

CREATE TABLE dbo.Permissions (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Permissions_Id DEFAULT (NEWSEQUENTIALID()),
    Code               NVARCHAR(100)    NOT NULL,   -- e.g.: admin, workflow.design (PermissionCatalog)
    TemplateWorkflowId UNIQUEIDENTIFIER NULL,       -- NULL = general rule; filled = that process's own rule (FK below with ALTER)
    AssignmentId       UNIQUEIDENTIFIER NULL,       -- who has it: assignment (FK below with ALTER); NULL = nobody
    CreatedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_Permissions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt          DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    ProjectId          UNIQUEIDENTIFIER NULL,       -- filled = that project's own rule (work tracking; FK below with ALTER)
    CONSTRAINT PK_Permissions PRIMARY KEY (Id),
    CONSTRAINT UQ_Permissions_CodeScope UNIQUE (Code, TemplateWorkflowId, ProjectId),
    CONSTRAINT CK_Permissions_OneScope CHECK (TemplateWorkflowId IS NULL OR ProjectId IS NULL)
);
GO

-- Permission catalog: the codes the code checks (App.Application/Features/Access/PermissionCodes).
-- A contract, not data: a new code is added first here and in PermissionCodes, together.
-- Who can start: the assignment of the process's start step (TemplateWorkflowSteps.AssignmentId -> Assignees).
-- Who sees: the participants and the management chains (RequestAccess). Neither is a permission.
INSERT INTO dbo.Permissions (Code) VALUES
    (N'admin'),             -- administration; given to the Administrator position, its holder has every permission
    (N'workflow.design'),   -- process design; the general rule also allows creating a new process
    (N'project.browse'),    -- work tracking: sees the project and its tickets (the general rule is every project's default)
    (N'project.work'),      -- work tracking: opens, edits, moves tickets, writes comments (includes seeing)
    (N'project.admin');     -- work tracking: manages the project (includes working); the general rule also allows opening new projects
GO

/* ============================================================================
   3) DESIGN (Template)
   The flow skeleton is defined here; running work is not written to these tables.
   ============================================================================ */

/* Process groups (user decision 2026-10-08): a breakdown under Processes in the menu (Products, Buying,
   Sales...). The admin creates the group from the Design screen and puts the process in it; the name is in one
   place (this row). A group is visible to a person who can open at least one process or list in it (menu rule).
   It is not part of the version. */
CREATE TABLE dbo.TemplateWorkflowGroups (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfGroups_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(100)    NOT NULL,
    SortOrder INT              NOT NULL CONSTRAINT DF_TplWfGroups_SortOrder DEFAULT (0),   -- order in the menu
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfGroups_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowGroups PRIMARY KEY (Id),
    CONSTRAINT UQ_TplWfGroups_Name UNIQUE (Name)
);
GO

CREATE TABLE dbo.TemplateWorkflows (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWorkflows_Id DEFAULT (NEWSEQUENTIALID()),
    Name      NVARCHAR(200)    NOT NULL,
    Status    NVARCHAR(20)     NOT NULL CONSTRAINT DF_TplWorkflows_Status DEFAULT (N'OnDesign'),  -- does it take new requests (admin): OnDesign never went live, Active, Passive (the selected version is kept)
    IsDeleted BIT              NOT NULL CONSTRAINT DF_TplWorkflows_IsDeleted DEFAULT (0),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWorkflows_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NULL,
    GroupId   UNIQUEIDENTIFIER NULL,   -- its group in the menu (TemplateWorkflowGroups); NULL = no group, directly under Processes
    IsReport  BIT              NOT NULL CONSTRAINT DF_TplWorkflows_IsReport DEFAULT (0),   -- report: one step, not started, opens directly; chosen on creation
    IsBackground BIT           NOT NULL CONSTRAINT DF_TplWorkflows_IsBackground DEFAULT (0),   -- background: a schedule/the API starts it, not in the menu; chosen on creation
    CONSTRAINT PK_TemplateWorkflows PRIMARY KEY (Id),
    CONSTRAINT UQ_TemplateWorkflows_Name UNIQUE (Name),
    CONSTRAINT CK_TplWorkflows_Status CHECK (Status IN (N'OnDesign', N'Active', N'Passive')),
    CONSTRAINT CK_TplWorkflows_Kind CHECK (IsReport = 0 OR IsBackground = 0),
    CONSTRAINT FK_TplWorkflows_Group FOREIGN KEY (GroupId) REFERENCES dbo.TemplateWorkflowGroups (Id)
);
GO

CREATE INDEX IX_TplWorkflows_Group ON dbo.TemplateWorkflows (GroupId);
GO

-- A process's own permission rule (a Permissions row) goes together with the process.
ALTER TABLE dbo.Permissions ADD CONSTRAINT FK_Permissions_TemplateWorkflow
    FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id) ON DELETE CASCADE;
GO

/* Assignments: the "who" lists in a single structure (user decision 2026-10-07). An assignment (Assignments) is a
   list; its assignees (Assignees) are resolved to people at query time, the people are not stored. A place that needs
   the list keeps a single GUID (step: who does it, who watches; later permission and delegation). AssigneeType tells
   which column is filled:
     User              -> the person in UserId
     Position          -> the person(s) in the position in PositionId
     Department        -> the employees of the department in DepartmentId (not its sub-departments)
     DepartmentTree    -> the employees of the department in DepartmentId and of all its sub-departments
     DepartmentManager -> the manager of the department in DepartmentId
     InitiatorManager  -> the manager of the person who started the flow (from the position chain)
     Initiator         -> the person who started the flow themselves
     Everyone          -> everyone (the "who starts" list and permission rules)
   IsExcluded = 1: this row's people are removed from the list ("-").                                    */
CREATE TABLE dbo.Assignments (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Assignments_Id DEFAULT (NEWSEQUENTIALID()),
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_Assignments_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Assignments PRIMARY KEY (Id)
);
GO

CREATE TABLE dbo.Assignees (
    Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Assignees_Id DEFAULT (NEWSEQUENTIALID()),
    AssignmentId UNIQUEIDENTIFIER NOT NULL,
    AssigneeType NVARCHAR(30)     NOT NULL,
    UserId       UNIQUEIDENTIFIER NULL,
    PositionId   UNIQUEIDENTIFIER NULL,
    DepartmentId UNIQUEIDENTIFIER NULL,
    IsExcluded   BIT              NOT NULL CONSTRAINT DF_Assignees_IsExcluded DEFAULT (0),
    CreatedAt    DATETIME2(0)     NOT NULL CONSTRAINT DF_Assignees_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_Assignees PRIMARY KEY (Id),
    CONSTRAINT FK_Assignees_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id) ON DELETE CASCADE,
    CONSTRAINT FK_Assignees_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_Assignees_Position FOREIGN KEY (PositionId) REFERENCES dbo.Positions (Id),
    CONSTRAINT FK_Assignees_Department FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments (Id),
    CONSTRAINT CK_Assignees_Target CHECK (
        (AssigneeType = N'User'              AND UserId IS NOT NULL AND PositionId IS NULL     AND DepartmentId IS NULL)
     OR (AssigneeType = N'Position'          AND UserId IS NULL     AND PositionId IS NOT NULL AND DepartmentId IS NULL)
     OR (AssigneeType IN (N'Department', N'DepartmentTree', N'DepartmentManager')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NOT NULL)
     OR (AssigneeType IN (N'InitiatorManager', N'Initiator', N'Everyone')
                                             AND UserId IS NULL     AND PositionId IS NULL     AND DepartmentId IS NULL))
);
GO

-- The same target is not added to the same list twice (NULLs count as equal: unfiltered unique index).
CREATE UNIQUE INDEX UQ_Assignees_Target ON dbo.Assignees (AssignmentId, AssigneeType, UserId, PositionId, DepartmentId);
GO

-- "What I watch": the lists where the person has a direct row (position and department rows come from the resolver).
CREATE INDEX IX_Assignees_User ON dbo.Assignees (UserId);
GO

-- Who a permission rule covers: person, position, department rows (IsExcluded = 1: permission taken away).
ALTER TABLE dbo.Permissions ADD CONSTRAINT FK_Permissions_Assignment
    FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id);
GO

/* The steps of the flow skeleton. Who does the step is in the assignment in AssignmentId, who watches it in
   WatchAssignmentId (several targets per step). There is no end step: an action with no path ends that
   branch; when no open task remains, the process becomes Completed.                   */
CREATE TABLE dbo.TemplateWorkflowSteps (
    Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfSteps_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowId   UNIQUEIDENTIFIER NOT NULL,
    Name                 NVARCHAR(200)    NOT NULL,
    StepType             NVARCHAR(20)     NOT NULL,
    SortOrder            INT              NOT NULL CONSTRAINT DF_TplWfSteps_SortOrder DEFAULT (0),
    TimerMinutes         INT              NULL,   -- Timer: if the step waits this many minutes...
    TimerActionId        UNIQUEIDENTIFIER NULL,   -- ...this action is taken by itself (FK below with ALTER)
    AssignmentId         UNIQUEIDENTIFIER NULL,   -- who does the step (on Start: who starts); NULL = nobody
    WatchAssignmentId    UNIQUEIDENTIFIER NULL,   -- who watches the step; NULL = nobody
    CreatedAt            DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfSteps_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt            DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowSteps PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfSteps_Template FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT FK_TplWfSteps_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT FK_TplWfSteps_WatchAssignment FOREIGN KEY (WatchAssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT CK_TplWfSteps_StepType CHECK (StepType IN (N'Start', N'Task', N'Condition')),   -- Approval removed in 0036 (same as Task)
    -- Timer: both filled together or both empty together
    CONSTRAINT CK_TplWfSteps_Timer CHECK (
        (TimerMinutes IS NULL AND TimerActionId IS NULL)
     OR (TimerMinutes > 0 AND TimerActionId IS NOT NULL))
);
GO

CREATE INDEX IX_TplWfSteps_TemplateId ON dbo.TemplateWorkflowSteps (TemplateWorkflowId);
GO

/* The actions that can be taken in a template step (the options offered on screen):
   e.g. "Approve" and "Reject" for an approval step. An action taken at runtime
   (WorkflowStepActions) points to this definition.                           */
CREATE TABLE dbo.TemplateWorkflowStepActions (
    Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfStepActs_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowStepId UNIQUEIDENTIFIER NOT NULL,
    ActionName             NVARCHAR(100)    NOT NULL,   -- Approve, Reject, Complete...
    SortOrder              INT              NOT NULL CONSTRAINT DF_TplWfStepActs_SortOrder DEFAULT (0),
    CreatedAt              DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfStepActs_CreatedAt DEFAULT (SYSUTCDATETIME()),
    -- Visibility: hide on the first arrival at the step / on a re-arrival (the process has an earlier row of this step).
    -- Both 0: always visible; both cannot be 1 together (it would never be visible).
    HideOnFirstVisit       BIT              NOT NULL CONSTRAINT DF_TplWfStepActs_HideOnFirstVisit DEFAULT (0),
    HideOnRevisit          BIT              NOT NULL CONSTRAINT DF_TplWfStepActs_HideOnRevisit DEFAULT (0),
    UpdatedAt              DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowStepActions PRIMARY KEY (Id),
    CONSTRAINT UQ_TplWfStepActs_StepAction UNIQUE (TemplateWorkflowStepId, ActionName),
    CONSTRAINT FK_TplWfStepActs_Step FOREIGN KEY (TemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT CK_TplWfStepActs_Visible CHECK (NOT (HideOnFirstVisit = 1 AND HideOnRevisit = 1))
);
GO

-- Step -> the action the timer takes (circular relation: with ALTER after the action table is created)
ALTER TABLE dbo.TemplateWorkflowSteps ADD
    CONSTRAINT FK_TplWfSteps_TimerAction FOREIGN KEY (TimerActionId) REFERENCES dbo.TemplateWorkflowStepActions (Id);
GO

/* Scheduled start (user decision 2026-10-07): starts the process by itself at set times,
   on someone's behalf. A process can have several schedules.
   A schedule is an actor (Id = Actors.Id, ActorType = Schedule): the Start action of the process it
   started points to it; the last run derives from there (not stored), the next run is
   computed from StartsAt + Repeat. The Actors row of a deleted schedule stays.        */
CREATE TABLE dbo.TemplateWorkflowSchedules (
    Id                           UNIQUEIDENTIFIER NOT NULL,   -- also Actors.Id ("who did it" in the processes it starts)
    TemplateWorkflowStepActionId UNIQUEIDENTIFIER NOT NULL,   -- the Start step's action ("Send"); process and step derive from it
    OnBehalfOfUserId             UNIQUEIDENTIFIER NOT NULL,   -- on whose behalf it starts (the process's initiator)
    [Repeat]                     NVARCHAR(20)     NOT NULL,   -- Once | Daily | Weekly | Monthly
    StartsAt                     DATETIME2(0)     NOT NULL,   -- first run (UTC); hour, weekday, day of month come from here
    Problem                      NVARCHAR(400)    NULL,       -- why it could not start; if filled, it stops ("Try again" clears it)
    CreatedAt                    DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfSchedules_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt                    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowSchedules PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfSchedules_Actor FOREIGN KEY (Id) REFERENCES dbo.Actors (Id),
    CONSTRAINT FK_TplWfSchedules_Action FOREIGN KEY (TemplateWorkflowStepActionId) REFERENCES dbo.TemplateWorkflowStepActions (Id),
    CONSTRAINT FK_TplWfSchedules_User FOREIGN KEY (OnBehalfOfUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_TplWfSchedules_Repeat CHECK ([Repeat] IN (N'Once', N'Daily', N'Weekly', N'Monthly'))
);
GO

CREATE INDEX IX_TplWfSchedules_Action ON dbo.TemplateWorkflowSchedules (TemplateWorkflowStepActionId);
GO

/* Transitions between steps: "if this action is taken in this step, the next step is that one".
   TemplateWorkflowStepActionId is the definition of the action that triggers the transition
   (e.g.: "Approve" -> HR Approval). If NULL, it is an automatic path that needs no
   action (the exit from the Start step, a Condition step).
   The condition is not kept in the database: if App.Processes has a C# method marked with this
   transition's GUID ([Transition("<Id>")]), that is the condition; otherwise the path is
   unconditional. EVERY matching transition for the same (FromStep, action) is followed (no
   order; if two paths match, the process splits into parallel branches). README decision 2.      */
CREATE TABLE dbo.TemplateWorkflowTransitions (
    Id                           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfTransitions_Id DEFAULT (NEWSEQUENTIALID()),
    FromStepId                   UNIQUEIDENTIFIER NOT NULL,
    ToStepId                     UNIQUEIDENTIFIER NOT NULL,
    TemplateWorkflowStepActionId UNIQUEIDENTIFIER NULL,   -- the triggering action; NULL = automatic transition
    CreatedAt                    DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfTransitions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt                    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowTransitions PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfTransitions_FromStep FOREIGN KEY (FromStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfTransitions_ToStep FOREIGN KEY (ToStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfTransitions_Action FOREIGN KEY (TemplateWorkflowStepActionId) REFERENCES dbo.TemplateWorkflowStepActions (Id),
    CONSTRAINT CK_TplWfTransitions_NoSelfLoop CHECK (FromStepId <> ToStepId)
);
GO

CREATE INDEX IX_TplWfTransitions_FromStep ON dbo.TemplateWorkflowTransitions (FromStepId, TemplateWorkflowStepActionId);
GO

/* Sub-processes, design (user decision 2026-10-12): which processes a step starts.
   Row = "this step (ParentTemplateWorkflowStepId) starts that process (ChildTemplateWorkflowId)".
   Step <-> process is many-to-many: a step can start several different processes, a process can be the
   sub-process of many steps; a process can also start itself (no rule). No new step
   type: StepType doesn't change. Runtime counterpart: WorkflowInstances.ParentWorkflowStepId.                       */
CREATE TABLE dbo.TemplateWorkflowRelations (
    Id                           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfRelations_Id DEFAULT (NEWSEQUENTIALID()),
    ParentTemplateWorkflowStepId UNIQUEIDENTIFIER NOT NULL,   -- the step that starts the sub-process
    ChildTemplateWorkflowId      UNIQUEIDENTIFIER NOT NULL,   -- the process to start
    CreatedAt                    DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfRelations_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_TemplateWorkflowRelations PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfRelations_ParentStep FOREIGN KEY (ParentTemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfRelations_ChildWorkflow FOREIGN KEY (ChildTemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT UQ_TplWfRelations_Pair UNIQUE (ParentTemplateWorkflowStepId, ChildTemplateWorkflowId)
);
GO

CREATE INDEX IX_TplWfRelations_ChildWorkflow ON dbo.TemplateWorkflowRelations (ChildTemplateWorkflowId);   -- "which steps start this process"
GO

/* The process's form fields. Bound by GUID: the property in the form class carries [Field("<Id>")],
   the value is stored in FormData under the field's GUID; Code/Label can change.
   The DataType of a field that has been used is not changed (a new field is opened); deletion
   is soft, old values stay readable.                                    */
CREATE TABLE dbo.TemplateWorkflowFields (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfFields_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    Code               NVARCHAR(100)    NOT NULL,   -- code name (the property in the form class)
    Label              NVARCHAR(200)    NOT NULL,
    DataType           NVARCHAR(20)     NOT NULL,
    SortOrder          INT              NOT NULL CONSTRAINT DF_TplWfFields_SortOrder DEFAULT (0),
    IsDeleted          BIT              NOT NULL CONSTRAINT DF_TplWfFields_IsDeleted DEFAULT (0),
    CreatedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfFields_CreatedAt DEFAULT (SYSUTCDATETIME()),
    -- Table column: the Table field it belongs to (NULL = top-level field). A table's value in FormData
    -- is an array of rows; each row is column GUID -> value.
    ParentFieldId      UNIQUEIDENTIFIER NULL,
    UpdatedAt          DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowFields PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfFields_Template FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT FK_TplWfFields_Parent FOREIGN KEY (ParentFieldId) REFERENCES dbo.TemplateWorkflowFields (Id),
    -- Reference: a row chosen from a table; in FormData { "id", "text" } (Id + the name at the moment it was chosen).
    CONSTRAINT CK_TplWfFields_DataType CHECK (DataType IN (N'Text', N'Number', N'Decimal', N'Date', N'Bool', N'Table', N'Reference', N'Files')),
    -- Tables don't nest: a Table field cannot itself be a column of a table.
    CONSTRAINT CK_TplWfFields_TableTopLevel CHECK (NOT (DataType = N'Table' AND ParentFieldId IS NOT NULL))
);
-- The code name is unique at the top level and among each table's columns (a NULL parent counts as one group).
CREATE UNIQUE INDEX UQ_TplWfFields_ActiveCode ON dbo.TemplateWorkflowFields (TemplateWorkflowId, ParentFieldId, Code) WHERE IsDeleted = 0;
GO

/* Which field on which step: if there is no row, the field is hidden on that step.
   ReadOnly is shown; Editable is edited; Required is edited and mandatory. */
CREATE TABLE dbo.TemplateWorkflowStepFields (
    TemplateWorkflowStepId  UNIQUEIDENTIFIER NOT NULL,
    TemplateWorkflowFieldId UNIQUEIDENTIFIER NOT NULL,
    Mode                    NVARCHAR(20)     NOT NULL,
    CreatedAt               DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfStepFields_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt               DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowStepFields PRIMARY KEY (TemplateWorkflowStepId, TemplateWorkflowFieldId),
    CONSTRAINT FK_TplWfStepFields_Step FOREIGN KEY (TemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_TplWfStepFields_Field FOREIGN KEY (TemplateWorkflowFieldId) REFERENCES dbo.TemplateWorkflowFields (Id),
    CONSTRAINT CK_TplWfStepFields_Mode CHECK (Mode IN (N'ReadOnly', N'Editable', N'Required'))
);
GO

/* The process's published design (v1, v2...): steps, actions, paths,
   assignments, fields, step modes and pages in a single JSON (Content). Created
   only on Publish; its content never changes. New requests start with the process's
   active version (IsActive; at most one per process, UQ_TplWfVersions_Active);
   the others are passive. Activating/deactivating is the admin's job.                      */
CREATE TABLE dbo.TemplateWorkflowVersions (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TplWfVersions_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    Number             INT              NOT NULL,
    Content            NVARCHAR(MAX)    NOT NULL,
    CreatedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_TplWfVersions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    IsActive           BIT              NOT NULL CONSTRAINT DF_TplWfVersions_IsActive DEFAULT (0),
    UpdatedAt          DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_TemplateWorkflowVersions PRIMARY KEY (Id),
    CONSTRAINT FK_TplWfVersions_Template FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT UQ_TplWfVersions_Number UNIQUE (TemplateWorkflowId, Number),
    CONSTRAINT CK_TplWfVersions_Content CHECK (ISJSON(Content) = 1)
);
GO

CREATE UNIQUE INDEX UQ_TplWfVersions_Active ON dbo.TemplateWorkflowVersions (TemplateWorkflowId) WHERE IsActive = 1;
GO

/* ============================================================================
   4) RUNTIME
   ============================================================================ */

/* Every started flow is an instance: "Ahmet's leave request of March 3".
   It points directly to the template; if the template is edited, running work also sees the new
   design (submitted steps open with their own version). FormData keeps the process's business
   data (leave dates, description etc.) as JSON.                  */
-- Request number: digits only, unique, generated by the database (there can be gaps; the number is an identity,
-- not an order).
CREATE SEQUENCE dbo.RequestNumbers AS BIGINT START WITH 1 INCREMENT BY 1 NO CACHE;
GO

CREATE TABLE dbo.WorkflowInstances (
    Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_WfInstances_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    InitiatorUserId    UNIQUEIDENTIFIER NOT NULL,
    Status             NVARCHAR(20)     NOT NULL CONSTRAINT DF_WfInstances_Status DEFAULT (N'Running'),
    FormData           NVARCHAR(MAX)    NULL,
    StartedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_WfInstances_StartedAt DEFAULT (SYSUTCDATETIME()),
    CompletedAt        DATETIME2(0)     NULL,
    RequestNumber      BIGINT           NOT NULL CONSTRAINT DF_WfInstances_RequestNumber DEFAULT (NEXT VALUE FOR dbo.RequestNumbers),
    TemplateWorkflowVersionId UNIQUEIDENTIFIER NULL,   -- the version it started on and ends with (NULL: from before versions)
    ParentWorkflowStepId UNIQUEIDENTIFIER NULL,   -- if a sub-process: the step that started it (in the parent process); FK below with ALTER
    UpdatedAt            DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    ProjectTicketId      UNIQUEIDENTIFIER NULL,   -- if started from a ticket (work tracking), that ticket; FK below with ALTER
    CONSTRAINT PK_WorkflowInstances PRIMARY KEY (Id),
    CONSTRAINT UQ_WfInstances_RequestNumber UNIQUE (RequestNumber),
    CONSTRAINT FK_WfInstances_Template FOREIGN KEY (TemplateWorkflowId) REFERENCES dbo.TemplateWorkflows (Id),
    CONSTRAINT FK_WfInstances_Initiator FOREIGN KEY (InitiatorUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_WfInstances_Version FOREIGN KEY (TemplateWorkflowVersionId) REFERENCES dbo.TemplateWorkflowVersions (Id),
    -- Running: there is an open task; Completed: no open task remains; Cancelled: (awaiting a decision)
    CONSTRAINT CK_WfInstances_Status CHECK (Status IN (N'Running', N'Completed', N'Cancelled')),
    CONSTRAINT CK_WfInstances_FormData CHECK (FormData IS NULL OR ISJSON(FormData) = 1)
);
GO

CREATE INDEX IX_WfInstances_Initiator ON dbo.WorkflowInstances (InitiatorUserId);
CREATE INDEX IX_WfInstances_Version ON dbo.WorkflowInstances (TemplateWorkflowVersionId);
CREATE INDEX IX_WfInstances_Status ON dbo.WorkflowInstances (Status);
GO

/* The real work steps. They are generated from the definition in TemplateWorkflowSteps as the
   instance moves on. Whom the step falls to is not stored separately: the template
   step's assignment (Assignments/Assignees) is evaluated at query time.
   There is no separate status column: on a Task row, if WorkflowStepActionId is
   NULL the task is waiting, if filled it is done. A Start row opened by a path
   (TemplateWorkflowTransitionId filled) is also a task: the requester corrects it and
   resubmits. The process's first Start row and the Condition rows are only a "passed
   through here" record, they don't wait. In parallel branches there can be several rows
   from the same template step. The engine first writes the action, then opens the targets of
   the matching paths, and looks last: if no waiting task remains, the process becomes
   Completed (all in a single save).                                        */
CREATE TABLE dbo.WorkflowSteps (
    Id                           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_WfSteps_Id DEFAULT (NEWSEQUENTIALID()),
    WorkflowInstanceId           UNIQUEIDENTIFIER NOT NULL,
    TemplateWorkflowStepId       UNIQUEIDENTIFIER NOT NULL,   -- which template step it was generated from
    TemplateWorkflowTransitionId UNIQUEIDENTIFIER NULL,       -- which transition opened this row (NULL = process start)
    WorkflowStepActionId         UNIQUEIDENTIFIER NULL,       -- the action taken on the step (one action per step); FK below with ALTER
    TimerProblem                 NVARCHAR(400)    NULL,   -- the timer tried the action but failed (the reason); if filled, no retry
    DelegationAssignmentId       UNIQUEIDENTIFIER NULL,   -- whom the step was delegated to then (assignment; NULL = nobody)
    CreatedAt                    DATETIME2(0)     NOT NULL CONSTRAINT DF_WfSteps_CreatedAt DEFAULT (SYSUTCDATETIME()),
    FieldValues                  NVARCHAR(MAX)    NULL,   -- the values of the fields shown on that step (field GUID -> value)
    SearchText                   NVARCHAR(MAX)    NULL,   -- the text to search (values only; comments are not included)
    UpdatedAt                    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_WorkflowSteps PRIMARY KEY (Id),
    CONSTRAINT FK_WfSteps_Instance FOREIGN KEY (WorkflowInstanceId) REFERENCES dbo.WorkflowInstances (Id),
    CONSTRAINT FK_WfSteps_TemplateStep FOREIGN KEY (TemplateWorkflowStepId) REFERENCES dbo.TemplateWorkflowSteps (Id),
    CONSTRAINT FK_WfSteps_Transition FOREIGN KEY (TemplateWorkflowTransitionId) REFERENCES dbo.TemplateWorkflowTransitions (Id),
    CONSTRAINT FK_WfSteps_DelegationAssignment FOREIGN KEY (DelegationAssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT CK_WfSteps_FieldValues CHECK (FieldValues IS NULL OR ISJSON(FieldValues) = 1)
);
GO

CREATE INDEX IX_WfSteps_Instance ON dbo.WorkflowSteps (WorkflowInstanceId);
CREATE INDEX IX_WfSteps_Action   ON dbo.WorkflowSteps (WorkflowStepActionId);   -- waiting work: WorkflowStepActionId IS NULL
CREATE INDEX IX_WfSteps_CreatedAt ON dbo.WorkflowSteps (CreatedAt);              -- search results newest first
GO

/* Sub-processes, runtime (user decision 2026-10-12): a sub-process's row points to the step that started it
   - WorkflowInstances.ParentWorkflowStepId (NULL = not a sub-process). The parent process always starts a new
   process, it doesn't attach to a running one: every sub-process has a single parent (one-to-many; the
   many-to-many table WorkflowInstanceRelations of 0037 was removed in 0038). The parent process itself is read
   from the step (WorkflowSteps.WorkflowInstanceId), no separate column. The two tables point to each other, so
   the FK is here. */
ALTER TABLE dbo.WorkflowInstances
    ADD CONSTRAINT FK_WfInstances_ParentStep FOREIGN KEY (ParentWorkflowStepId) REFERENCES dbo.WorkflowSteps (Id);
GO

CREATE INDEX IX_WfInstances_ParentStep ON dbo.WorkflowInstances (ParentWorkflowStepId);   -- "the sub-processes this step started"
GO

/* The record of the action taken on a step: which action (FK to the template definition),
   who, when. WorkflowStepActionId on the step side points to this record;
   one action is taken per step. Who: ActorId (Actors) is always filled - for a person
   the same GUID as Users.Id, for the timer the Timer row.                      */
CREATE TABLE dbo.WorkflowStepActions (
    Id                           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_WfStepActions_Id DEFAULT (NEWSEQUENTIALID()),
    TemplateWorkflowStepActionId UNIQUEIDENTIFIER NOT NULL,   -- the definition of the action taken (has ActionName)
    ActorId                      UNIQUEIDENTIFIER NOT NULL,   -- who took the action (Actors: a person or the timer)
    CreatedAt                    DATETIME2(0)     NOT NULL CONSTRAINT DF_WfStepActions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_WorkflowStepActions PRIMARY KEY (Id),
    CONSTRAINT FK_WfStepActions_TemplateAction FOREIGN KEY (TemplateWorkflowStepActionId) REFERENCES dbo.TemplateWorkflowStepActions (Id),
    CONSTRAINT FK_WfStepActions_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id)
);
GO

-- Step -> the action taken (with ALTER because WorkflowStepActions is created at this point)
ALTER TABLE dbo.WorkflowSteps
    ADD CONSTRAINT FK_WfSteps_Action FOREIGN KEY (WorkflowStepActionId) REFERENCES dbo.WorkflowStepActions (Id);
GO

CREATE INDEX IX_WfStepActions_TemplateAction ON dbo.WorkflowStepActions (TemplateWorkflowStepActionId);
CREATE INDEX IX_WfStepActions_Actor ON dbo.WorkflowStepActions (ActorId);   -- "what this person did"
GO

/* ============================================================================
   5) SUPPORT
   ============================================================================ */

/* Delegation: the people in the assignment (AssignmentId -> Assignees: person, position, department; except "-")
   also do FromUser's tasks in the date range; the person is not their own delegate even if they are on the list.
   Delegating a single running step at that moment is separate: WorkflowSteps.DelegationAssignmentId. */
CREATE TABLE dbo.Delegations (
    Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Delegations_Id DEFAULT (NEWSEQUENTIALID()),
    FromUserId   UNIQUEIDENTIFIER NOT NULL,
    AssignmentId UNIQUEIDENTIFIER NOT NULL,   -- who the delegates are (assignment)
    StartDate    DATETIME2(0)     NOT NULL,
    EndDate      DATETIME2(0)     NOT NULL,
    IsDeleted    BIT              NOT NULL CONSTRAINT DF_Delegations_IsDeleted DEFAULT (0),
    CreatedAt    DATETIME2(0)     NOT NULL CONSTRAINT DF_Delegations_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never); set in one place on save
    CONSTRAINT PK_Delegations PRIMARY KEY (Id),
    CONSTRAINT FK_Delegations_FromUser FOREIGN KEY (FromUserId) REFERENCES dbo.Users (Id),
    CONSTRAINT FK_Delegations_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT CK_Delegations_DateRange CHECK (EndDate > StartDate)
);
GO

/* Uploaded files (user decision 2026-10-08): only the metadata is here, the content is in the file store
   (IFileStore; the first implementation is a folder on the server, Files:Path), named by the content's SHA-256
   hash - the same content is stored once. Whom it belongs to is not here: the owner keeps it in its own link table
   (item image: process.Inventory_ItemImage; later a step attachment). A file is never served statically; the
   screen that shows it (it checks the permission) gives a time-limited signed link. */
CREATE TABLE dbo.Files (
    Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Files_Id DEFAULT (NEWSEQUENTIALID()),
    Sha256      BINARY(32)       NOT NULL,   -- the content's hash = its name in the store
    Size        BIGINT           NOT NULL,
    ContentType NVARCHAR(100)    NOT NULL,   -- the type found from the content's first bytes (image/jpeg...)
    FileName    NVARCHAR(260)    NOT NULL,   -- the name given on upload
    ActorId     UNIQUEIDENTIFIER NOT NULL,   -- the uploader (Actors)
    CreatedAt   DATETIME2(0)     NOT NULL CONSTRAINT DF_Files_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Files PRIMARY KEY (Id),
    CONSTRAINT FK_Files_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT CK_Files_Size CHECK (Size > 0)
);
GO

CREATE INDEX IX_Files_Sha256 ON dbo.Files (Sha256);
GO

/* A person's own picture (user decision 2026-10-29): set and removed only by the person (Profile), shown wherever they
   are - their avatar. Read only through a signed link that serves a file while it is someone's picture. */
ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_PhotoFile FOREIGN KEY (PhotoFileId) REFERENCES dbo.Files (Id);
GO

CREATE INDEX IX_Users_PhotoFile ON dbo.Users (PhotoFileId);
GO

/* Audit log (user decision 2026-10-07): every change by the administration - process design, permissions,
   organization, delegation - who, when, which row, what happened, what each column was and what it became. The
   single place that writes the log to the database (AuditDbContextInterceptor) writes it in the same save: if the
   change is rolled back, its log is rolled back too. Running processes are not here (WorkflowStepActions is
   already a record). The rows written in one save have the same CreatedAt (one operation = the same moment). */
CREATE TABLE dbo.AuditLogs (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_AuditLogs_Id DEFAULT (NEWSEQUENTIALID()),
    ActorId   UNIQUEIDENTIFIER NOT NULL,   -- who made the change (Actors; a person)
    CreatedAt DATETIME2(3)     NOT NULL,   -- one save operation = the same moment
    TableName NVARCHAR(128)    NOT NULL,   -- the changed table (dbo)
    RowId     UNIQUEIDENTIFIER NOT NULL,   -- the Id of the changed row
    Operation NVARCHAR(10)     NOT NULL,   -- Added | Modified | Deleted
    Changes   NVARCHAR(MAX)    NULL,       -- {"Column": [old, new]}; old is null when added, new is null when deleted
    CONSTRAINT PK_AuditLogs PRIMARY KEY (Id),
    CONSTRAINT FK_AuditLogs_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT CK_AuditLogs_Operation CHECK (Operation IN (N'Added', N'Modified', N'Deleted')),
    CONSTRAINT CK_AuditLogs_Changes CHECK (Changes IS NULL OR ISJSON(Changes) = 1)
);
GO

CREATE INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs (CreatedAt);       -- newest first
CREATE INDEX IX_AuditLogs_Actor     ON dbo.AuditLogs (ActorId);         -- what this person did
CREATE INDEX IX_AuditLogs_Row       ON dbo.AuditLogs (TableName, RowId); -- the history of this row
GO

-- Entries are not changed (deletion only when the retention period ends: Audit:RetentionDays).
CREATE TRIGGER dbo.TR_AuditLogs_NoUpdate ON dbo.AuditLogs INSTEAD OF UPDATE
AS
    THROW 50001, 'Audit log entries cannot be changed.', 1;
GO

/* Sign-in log: every sign-in, sign-out, failed attempt, lockout and password/two-step sign-in
   change is a row. The lockout is not stored, it is derived from here: the failed attempts after the
   last successful sign-in (or the unlock, the password setting) are counted
   (Auth:LockoutAttempts -> LockedOut, after Auth:LockoutsBeforeStop lockouts ->
   Stopped; only an administrator opens Stopped: Unlocked). If the person is unknown, the typed
   e-mail is kept; if known, the e-mail is read from the person's row. Not changed;
   deletion only by the retention period (Auth:SignInRetentionDays), the last rows that set
   the person's status stay. */
CREATE TABLE dbo.SignInEvents (
    Id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_SignInEvents_Id DEFAULT (NEWSEQUENTIALID()),
    UserId    UNIQUEIDENTIFIER NULL,       -- whose; NULL = nobody with this e-mail
    Email     NVARCHAR(256)    NULL,       -- only if the person is unknown: the typed e-mail
    Kind      NVARCHAR(30)     NOT NULL,
    Reason    NVARCHAR(30)     NULL,       -- only Failed: the reason
    IpAddress NVARCHAR(45)     NULL,
    UserAgent NVARCHAR(400)    NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_SignInEvents_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_SignInEvents PRIMARY KEY (Id),
    CONSTRAINT FK_SignInEvents_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_SignInEvents_Who CHECK ((UserId IS NULL AND Email IS NOT NULL) OR (UserId IS NOT NULL AND Email IS NULL)),
    CONSTRAINT CK_SignInEvents_Kind CHECK (Kind IN (N'SignedIn', N'SignedOut', N'Failed', N'LockedOut', N'Stopped', N'Unlocked',
        N'PasswordSet', N'PasswordChanged', N'PasswordReset', N'TwoFactorChanged', N'TwoFactorFailed', N'SignedOutEverywhere')),
    CONSTRAINT CK_SignInEvents_Reason CHECK ((Kind = N'Failed' AND Reason IN (N'WrongPassword', N'UnknownEmail', N'NoPassword', N'Removed', N'TooMany'))
        OR (Kind <> N'Failed' AND Reason IS NULL))
);
GO

CREATE INDEX IX_SignInEvents_User      ON dbo.SignInEvents (UserId, CreatedAt); -- lockout calculation, the person's history
CREATE INDEX IX_SignInEvents_CreatedAt ON dbo.SignInEvents (CreatedAt);         -- newest first, retention period
GO

CREATE TRIGGER dbo.TR_SignInEvents_NoUpdate ON dbo.SignInEvents INSTEAD OF UPDATE
AS
    THROW 50001, 'Sign-in events cannot be changed.', 1;
GO

/* A person's phones that get push notifications (user decision 2026-10-28, the mobile app): one row per push token,
   written by the app after every sign-in and start (PUT api/Me/Devices), deleted on sign-out. Platform says which
   service carries its pushes: iOS Apple's (APNs), Android Google's (FCM). StampHash: SHA-256 of the person's
   SecurityStamp when it was written - after "sign out everywhere" or a password change the stamp changes and the
   row no longer counts (the sender deletes it). UpdatedAt: the last time the app wrote it; a row not written for
   Auth:RefreshDays is a phone whose session has ended and is deleted too. A push carries no content: the phone
   fetches the text from this server. */
CREATE TABLE dbo.UserDevices (
    Id         UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_UserDevices_Id DEFAULT (NEWSEQUENTIALID()),
    UserId     UNIQUEIDENTIFIER NOT NULL,
    Platform   NVARCHAR(20)     NOT NULL,   -- iOS | Android
    Token      NVARCHAR(400)    NOT NULL,   -- the push token Apple / Google gave the app
    StampHash  NVARCHAR(64)     NOT NULL,   -- SHA-256 (hex) of the person's SecurityStamp when written
    AppVersion NVARCHAR(40)     NULL,       -- the app's version, e.g. 1.0.0+12
    CreatedAt  DATETIME2(0)     NOT NULL CONSTRAINT DF_UserDevices_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt  DATETIME2(0)     NULL,
    CONSTRAINT PK_UserDevices PRIMARY KEY (Id),
    CONSTRAINT FK_UserDevices_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT UQ_UserDevices_Token UNIQUE (Token),
    CONSTRAINT CK_UserDevices_Platform CHECK (Platform IN (N'iOS', N'Android'))
);
GO

CREATE INDEX IX_UserDevices_User ON dbo.UserDevices (UserId);
GO

/* Process data models: the business data of process code lives in the process schema. The core API creates the
   tables (process.<Process>_<Model>) at startup from the [DataModel] classes,
   only by adding. DataModels: which model GUID owns which table.       */
EXEC (N'CREATE SCHEMA process AUTHORIZATION dbo');
GO

CREATE TABLE process.DataModels (
    ModelId   UNIQUEIDENTIFIER NOT NULL,
    TableName NVARCHAR(128)    NOT NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_DataModels_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_DataModels_UpdatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_DataModels PRIMARY KEY (ModelId),
    CONSTRAINT UQ_DataModels_TableName UNIQUE (TableName)
);
GO

/* Process migration record: which of the process's own migration files (the .sql files in the
   App.Processes/<Process>/Migrations folder) ran. Each file once, in name order, at API startup.                    */
CREATE TABLE process.DataMigrations (
    TemplateWorkflowId UNIQUEIDENTIFIER NOT NULL,
    FileName           NVARCHAR(200)    NOT NULL,
    AppliedAt          DATETIME2(0)     NOT NULL CONSTRAINT DF_DataMigrations_AppliedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_DataMigrations PRIMARY KEY (TemplateWorkflowId, FileName)
);
GO

/* ============================================================================
   6) WORK TRACKING (Jira-like; user decision 2026-10-13, migration 0041-0043)
   A project has tickets: the project is the outer container, the ticket the one inside. The names tell
   this order: Projects -> ProjectTickets -> ProjectTicketComments. Everything that belongs to the
   project starts with Project..., the shared definitions independent of a project start with Ticket...
   Person, position, department, permission (Permissions.ProjectId), the "who" list, actor
   and file (Files) are existing tables. The ticket flow is separate from the process engine: the
   ticket's status is in its own row (ProjectTickets.TicketStatusId), the allowed moves are in
   TicketWorkflowTransitions. Not stored: the key text (ERP-12 =
   Projects.Code + ProjectTickets.Number), the ticket's flow (from ProjectTicketTypes),
   the flow's statuses (InitialStatusId + the ends of the transitions), the new value of a
   change (the old value of the next change or the ticket's current value), the sprint's
   state (from its dates), the time spent and remaining (the sum of the entries), the people
   watching the ticket (resolved from Assignees rows).
   Three stages: 0041 the ticket record and flow; 0042 board and sprint; 0043 link,
   label, time, custom field, watchers.
   ============================================================================ */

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

/* Priorities (shared definition): Highest, High, Medium, Low, Lowest... SortOrder: the most important first. */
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
   "is it done" is read from it (Done). */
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

/* Ticket workflow: the path a ticket can follow between statuses. A new ticket opens with InitialStatusId. The flow's
   statuses are not stored separately: the initial status + the ends of the transitions. ProjectId (0054, user decision
   2026-10-30): NULL = a template (Administration; a new project starts from a copy of one), filled = that project's own
   workflow - a project edits only its own copy, a change never reaches another project. */
CREATE TABLE dbo.TicketWorkflows (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketWorkflows_Id DEFAULT (NEWSEQUENTIALID()),
    Name            NVARCHAR(200)    NOT NULL,
    InitialStatusId UNIQUEIDENTIFIER NOT NULL,   -- a new ticket's first status
    IsDeleted       BIT              NOT NULL CONSTRAINT DF_TicketWorkflows_IsDeleted DEFAULT (0),
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_TicketWorkflows_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt       DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    ProjectId       UNIQUEIDENTIFIER NULL,   -- the project whose own workflow it is; NULL = a template (FK below with ALTER)
    CONSTRAINT PK_TicketWorkflows PRIMARY KEY (Id),
    CONSTRAINT FK_TicketWorkflows_InitialStatus FOREIGN KEY (InitialStatusId) REFERENCES dbo.TicketStatuses (Id),
    CONSTRAINT UQ_TicketWorkflows_IdProject UNIQUE (Id, ProjectId)   -- composite FK target (a project uses only its own workflows)
);
GO

-- Definition names are unique among the non-deleted ones (the name of a deleted definition can be reused); a workflow's
-- name among the templates and within one project.
CREATE UNIQUE INDEX UQ_TicketTypes_ActiveName      ON dbo.TicketTypes (Name)      WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TicketPriorities_ActiveName ON dbo.TicketPriorities (Name) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TicketStatuses_ActiveName   ON dbo.TicketStatuses (Name)   WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UQ_TicketWorkflows_ActiveName  ON dbo.TicketWorkflows (ProjectId, Name) WHERE IsDeleted = 0;
GO

/* The flow's allowed moves: "you can go from this status to that status, the button says this". A move with no
   row cannot be made. FromStatusId NULL = from any status (unique constraints count NULL as one value: one per
   target). */
CREATE TABLE dbo.TicketWorkflowTransitions (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_TicketWfTransitions_Id DEFAULT (NEWSEQUENTIALID()),
    TicketWorkflowId UNIQUEIDENTIFIER NOT NULL,
    Name             NVARCHAR(100)    NOT NULL,   -- what the button says: Start progress, Resolve...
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

/* Project: the container where the tickets gather. Code is the start of the tickets' key (the ERP in ERP-12); the
   code of a deleted project is not given again either (so old tickets' keys don't get mixed up), hence unfiltered
   unique. The code can change (0054): the old one goes to ProjectFormerCodes, and a code is never in both tables
   (the rule is in code, under a lock). */
CREATE TABLE dbo.Projects (
    Id         UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Projects_Id DEFAULT (NEWSEQUENTIALID()),
    Code       NVARCHAR(10)     NOT NULL,
    Name       NVARCHAR(200)    NOT NULL,
    LeadUserId UNIQUEIDENTIFIER NOT NULL,   -- the person responsible for the project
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

-- A project's own permission rule (a Permissions row) goes together with the project.
ALTER TABLE dbo.Permissions ADD CONSTRAINT FK_Permissions_Project
    FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id) ON DELETE CASCADE;
GO

-- A project's own workflow (0054).
ALTER TABLE dbo.TicketWorkflows ADD CONSTRAINT FK_TicketWorkflows_Project
    FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id);
GO

/* A project's former codes (0054, user decision 2026-10-30): when the code changes, the old one is kept here, so an old
   key or link (ERP-12) still opens the ticket and no other project takes the code. Written once; when the project
   takes the code back, the row is deleted. */
CREATE TABLE dbo.ProjectFormerCodes (
    Code      NVARCHAR(10)     NOT NULL,   -- a code the project had before (the ERP of an old ERP-12)
    ProjectId UNIQUEIDENTIFIER NOT NULL,
    CreatedAt DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjFormerCodes_CreatedAt DEFAULT (SYSUTCDATETIME()),   -- when it stopped being the code
    CONSTRAINT PK_ProjectFormerCodes PRIMARY KEY (Code),
    CONSTRAINT FK_ProjFormerCodes_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id)
);
GO

CREATE INDEX IX_ProjFormerCodes_Project ON dbo.ProjectFormerCodes (ProjectId);
GO

/* The ticket types a project uses and each type's flow in that project. A ticket's flow is read from here
   (ProjectTickets has no flow column). The flow is the project's own (composite FK, 0054). */
CREATE TABLE dbo.ProjectTicketTypes (
    ProjectId        UNIQUEIDENTIFIER NOT NULL,
    TicketTypeId     UNIQUEIDENTIFIER NOT NULL,
    TicketWorkflowId UNIQUEIDENTIFIER NOT NULL,   -- this type's flow in this project (the project's own workflow)
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ProjTicketTypes_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt        DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_ProjectTicketTypes PRIMARY KEY (ProjectId, TicketTypeId),
    CONSTRAINT FK_ProjTicketTypes_Project FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (Id),
    CONSTRAINT FK_ProjTicketTypes_Type FOREIGN KEY (TicketTypeId) REFERENCES dbo.TicketTypes (Id),
    CONSTRAINT FK_ProjTicketTypes_Workflow FOREIGN KEY (TicketWorkflowId, ProjectId) REFERENCES dbo.TicketWorkflows (Id, ProjectId)
);
GO

/* A project's sprints: the tickets to be done in a set period. The state is not stored, it is read from the dates:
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
    CONSTRAINT UQ_ProjSprints_IdProject UNIQUE (Id, ProjectId),   -- composite FK target (a ticket and its sprint from the same project)
    CONSTRAINT CK_ProjSprints_CompletedStarted CHECK (CompletedAt IS NULL OR StartedAt IS NOT NULL),   -- a closed one must have started
    CONSTRAINT CK_ProjSprints_StartedHasEnd CHECK (StartedAt IS NULL OR EndDate IS NOT NULL),          -- a started one must have a planned end
    CONSTRAINT CK_ProjSprints_CompletedAfterStart CHECK (CompletedAt >= StartedAt)
);
GO

CREATE INDEX IX_ProjSprints_Project ON dbo.ProjectSprints (ProjectId);
CREATE UNIQUE INDEX UQ_ProjSprints_Active ON dbo.ProjectSprints (ProjectId) WHERE StartedAt IS NOT NULL AND CompletedAt IS NULL;
GO

/* A project's tickets: the central table of work tracking. Every ticket belongs to a single project (ProjectId). The
   key text is not stored: Projects.Code + Number (ERP-12). The ticket's status is only here (TicketStatusId).
   The ticket's type must be enabled in its project (composite FK -> ProjectTicketTypes); a ticket and its sprint
   must be from the same project (composite FK -> ProjectSprints). "Who has the ticket" is OwnerUserId (Assignee on
   screen); who can move it is a permission, not a column. Watchers are in the shared "who" list (WatchAssignmentId
   -> Assignments / Assignees: person, position, department); the list belongs to a single ticket, it is deleted
   when it becomes empty. */
CREATE TABLE dbo.ProjectTickets (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTickets_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectId        UNIQUEIDENTIFIER NOT NULL,   -- the ticket's project
    Number           INT              NOT NULL,   -- the number within the project: the 12 in ERP-12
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
    ProjectSprintId  UNIQUEIDENTIFIER NULL,       -- the sprint it is in; NULL = backlog
    BacklogRank      BIGINT           NULL,       -- backlog order (sparse number)
    StoryPoints      DECIMAL(5,1)     NULL,
    EstimateMinutes  INT              NULL,       -- estimate
    WatchAssignmentId UNIQUEIDENTIFIER NULL,      -- who watches the ticket (assignment); NULL = nobody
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
    CONSTRAINT CK_ProjTickets_NotOwnParent CHECK (ParentTicketId <> Id),
    CONSTRAINT FK_ProjTickets_Sprint FOREIGN KEY (ProjectSprintId, ProjectId) REFERENCES dbo.ProjectSprints (Id, ProjectId),
    CONSTRAINT FK_ProjTickets_WatchAssignment FOREIGN KEY (WatchAssignmentId) REFERENCES dbo.Assignments (Id)
);
GO

CREATE INDEX IX_ProjTickets_Parent ON dbo.ProjectTickets (ParentTicketId);   -- "the sub-tickets of this ticket"
CREATE INDEX IX_ProjTickets_Owner  ON dbo.ProjectTickets (OwnerUserId);      -- "the tickets I have"
CREATE INDEX IX_ProjTickets_Sprint ON dbo.ProjectTickets (ProjectSprintId);  -- "the tickets of this sprint"
GO

/* A ticket can start a designed process: the process's row points to the ticket that started it
   (NULL = not from a ticket). */
ALTER TABLE dbo.WorkflowInstances
    ADD CONSTRAINT FK_WfInstances_ProjectTicket FOREIGN KEY (ProjectTicketId) REFERENCES dbo.ProjectTickets (Id);
GO

CREATE INDEX IX_WfInstances_ProjectTicket ON dbo.WorkflowInstances (ProjectTicketId);   -- "the processes this ticket started"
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

/* A ticket's attachments: links a file in the existing Files table to the ticket (its metadata in Files, its content
   in the file store). A file belongs to a single ticket (primary key FileId). The uploader and the time are read
   from Files. */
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

/* A ticket's history: one save = one row (who, when, which change of the ticket this is). Only the value that
   GOES OLD is kept: if the status changed, the status left is here, typed (OldStatusId), the previous value of the
   other fields is in ProjectTicketChangeItems. The new value is not written: it is the old value of the next change,
   or, if there is no next one, the ticket's current value. Opening the ticket is not a change
   (ProjectTickets.CreatedAt, ReporterUserId). The rows are written once and don't change. */
CREATE TABLE dbo.ProjectTicketChanges (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketChanges_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectTicketId UNIQUEIDENTIFIER NOT NULL,
    Number          INT              NOT NULL,   -- which change of the ticket this is (order)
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

/* The people mentioned in a ticket (user decision 2026-10-27): built from the <@Id>s in the text of the description
   or of a comment, when it is written and when it is edited; a row is not updated, it is added or deleted. Who
   mentioned them and when is not stored: it is read from the comment (ProjectTicketCommentId) or from the record that
   changed the description (ProjectTicketChangeId); both NULL = in the description when the ticket was opened
   (ProjectTickets.CreatedAt, ReporterUserId). */
CREATE TABLE dbo.ProjectTicketMentions (
    Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ProjTicketMentions_Id DEFAULT (NEWSEQUENTIALID()),
    ProjectTicketId        UNIQUEIDENTIFIER NOT NULL,
    ProjectTicketCommentId UNIQUEIDENTIFIER NULL,       -- in a comment; NULL = in the description
    ProjectTicketChangeId  UNIQUEIDENTIFIER NULL,       -- entered the description with this change; NULL = on ticket creation
    UserId                 UNIQUEIDENTIFIER NOT NULL,   -- the person mentioned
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

/* The moment the notifications were read, one row per person (user decision 2026-10-27): moved to now when the inbox
   is opened; the ones after it are unread. The notification itself is not stored: assignment, comment and mention are
   derived from their own rows. No UpdatedAt: the only value of the row that changes is ReadAt. */
CREATE TABLE dbo.NotificationReads (
    UserId UNIQUEIDENTIFIER NOT NULL,
    ReadAt DATETIME2(0)     NOT NULL,   -- the moment they last opened the inbox
    CONSTRAINT PK_NotificationReads PRIMARY KEY (UserId),
    CONSTRAINT FK_NotificationReads_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
);
GO

/* A project's board columns (a single board per project; all ticket types in the same columns). */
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
    CONSTRAINT UQ_ProjBoardColumns_IdProject UNIQUE (Id, ProjectId)   -- composite FK target (the column belongs to the same project)
);
GO

/* Which status shows in which column. Primary key (project, status): a status falls into a single column in a
   project. A card's column = the column the ticket's status is bound to; a ticket in a status bound to no column
   doesn't show on the board. The column must be of the same project (composite FK). */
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

/* The link between two tickets (the tickets can also be from other projects). The same triple once; a ticket is
   not linked to itself. The row is written once and doesn't change (a change = delete + add). */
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

/* A project's label list. The name is unique among the project's non-deleted labels. */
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

/* The labels put on tickets (ticket <-> label many-to-many). The label must be from the ticket's own project (the
   rule is in code). CreatedAt tells when it was put on; when it is removed, the row is deleted. */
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

/* The time logged on a ticket. The total and the remaining are not stored: the sum of Minutes, its difference
   from EstimateMinutes. */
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

/* Custom fields (shared definition): the fields the administrator adds. DataType tells which column the value goes in
   (ProjectTicketFieldValues); the DataType of a field that has been used doesn't change (the rule is in code). */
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
    CONSTRAINT UQ_TicketFieldOptions_FieldId UNIQUE (TicketFieldId, Id)   -- composite FK target (the option belongs to that field)
);
GO

CREATE UNIQUE INDEX UQ_TicketFieldOptions_ActiveName ON dbo.TicketFieldOptions (TicketFieldId, Name) WHERE IsDeleted = 0;
GO

/* Which custom fields a project has on a ticket type (required or not, in which order). The type must be enabled in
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

/* A ticket's custom field values: one row per ticket + field (a field has a single value). The value goes in exactly
   one of the typed columns, by the field's DataType (CHECK); which one is filled is checked in code. The option must
   be an option of that field (composite FK). A field with no value has no row. */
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

/* The initial data of work tracking (migration 0044; Jira's defaults): the product comes ready to use on the first
   install, the admin can change all of it later (Ticket settings). "Software workflow": every status can be reached
   from every status (FromStatusId NULL), a card can be dragged to any column on the board. */
INSERT INTO dbo.TicketTypes (Name, Kind, SortOrder) VALUES
    (N'Epic', N'Epic', 1),
    (N'Story', N'Standard', 2),
    (N'Task', N'Standard', 3),
    (N'Bug', N'Standard', 4),
    (N'Sub-task', N'SubTask', 5);

INSERT INTO dbo.TicketPriorities (Name, SortOrder) VALUES
    (N'Highest', 1), (N'High', 2), (N'Medium', 3), (N'Low', 4), (N'Lowest', 5);

INSERT INTO dbo.TicketLinkTypes (OutwardName, InwardName) VALUES
    (N'blocks', N'is blocked by'),
    (N'relates to', N'relates to'),
    (N'duplicates', N'is duplicated by'),
    (N'clones', N'is cloned by');
GO

DECLARE @todo     UNIQUEIDENTIFIER = NEWID(),
        @progress UNIQUEIDENTIFIER = NEWID(),
        @review   UNIQUEIDENTIFIER = NEWID(),
        @done     UNIQUEIDENTIFIER = NEWID(),
        @flow     UNIQUEIDENTIFIER = NEWID();

INSERT INTO dbo.TicketStatuses (Id, Name, Category) VALUES
    (@todo, N'To Do', N'ToDo'),
    (@progress, N'In Progress', N'InProgress'),
    (@review, N'In Review', N'InProgress'),
    (@done, N'Done', N'Done');

INSERT INTO dbo.TicketWorkflows (Id, Name, InitialStatusId) VALUES (@flow, N'Software workflow', @todo);

INSERT INTO dbo.TicketWorkflowTransitions (TicketWorkflowId, Name, FromStatusId, ToStatusId) VALUES
    (@flow, N'To Do', NULL, @todo),
    (@flow, N'In Progress', NULL, @progress),
    (@flow, N'In Review', NULL, @review),
    (@flow, N'Done', NULL, @done);
GO

/* ============================================================================
   Chat (migration 0045): channels, a person's state in a channel, messages,
   the old text of an edited message.
   ============================================================================ */

/* Channel: public (Public; everyone sees it, a person who joins puts it in their sidebar), private (Private; only
   the people on its list - Assignments: person / position / department) or a direct message (Direct; fixed people,
   in ChannelMembers; it has no name). An archived channel is visible, it cannot be written to. Who opened the channel
   is not stored: the channel's members manage it. */
CREATE TABLE dbo.Channels (
    Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Channels_Id DEFAULT (NEWSEQUENTIALID()),
    Kind         NVARCHAR(20)     NOT NULL,
    Name         NVARCHAR(80)     NULL,   -- NULL for Direct
    Topic        NVARCHAR(250)    NULL,
    AssignmentId UNIQUEIDENTIFIER NULL,   -- who is in a Private one (Assignments); NULL for the others
    ArchivedAt   DATETIME2(0)     NULL,   -- NULL = open; filled = archived (visible, cannot be written to)
    CreatedAt    DATETIME2(0)     NOT NULL CONSTRAINT DF_Channels_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    CONSTRAINT PK_Channels PRIMARY KEY (Id),
    CONSTRAINT FK_Channels_Assignment FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id),
    CONSTRAINT CK_Channels_Kind CHECK (Kind IN (N'Public', N'Private', N'Direct', N'Assistant')),
    CONSTRAINT CK_Channels_Name CHECK ((Kind IN (N'Direct', N'Assistant') AND Name IS NULL) OR (Kind NOT IN (N'Direct', N'Assistant') AND Name IS NOT NULL)),
    CONSTRAINT CK_Channels_Assignment CHECK ((Kind = N'Private' AND AssignmentId IS NOT NULL) OR (Kind <> N'Private' AND AssignmentId IS NULL))
);
GO

CREATE UNIQUE INDEX UQ_Channels_Name ON dbo.Channels (Name) WHERE Name IS NOT NULL;   -- an archived channel keeps its name too
GO

/* A person's own state in a channel. In Public, the row's existence means "joined" (the row is deleted on leaving);
   in Private, access comes from the list, the row is created on the first read (or when muted); in Direct, the rows
   are the channel's people, written when the channel is opened and they don't change. LastReadNumber: the highest
   message number they read (the unread count derives from it). MutedAt: muted - not shown in bold, sends no
   notification, not counted in the menu badge (except a message that mentions the person). */
CREATE TABLE dbo.ChannelMembers (
    Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMembers_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelId      UNIQUEIDENTIFIER NOT NULL,
    UserId         UNIQUEIDENTIFIER NOT NULL,
    LastReadNumber INT              NOT NULL CONSTRAINT DF_ChanMembers_LastReadNumber DEFAULT (0),
    CreatedAt      DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMembers_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt      DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    MutedAt        DATETIME2(0)     NULL,   -- muted (NULL = not)
    CONSTRAINT PK_ChannelMembers PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMembers_Channel FOREIGN KEY (ChannelId) REFERENCES dbo.Channels (Id),
    CONSTRAINT FK_ChanMembers_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
    CONSTRAINT UQ_ChanMembers_User UNIQUE (ChannelId, UserId),
    CONSTRAINT CK_ChanMembers_LastReadNumber CHECK (LastReadNumber >= 0)
);
GO

CREATE INDEX IX_ChanMembers_User ON dbo.ChannelMembers (UserId);   -- "my channels"
GO

/* Message. Number: the order within the channel (the application gives it: the highest + 1 under the channel's
   lock); paging and unread come from it. Deletion is soft: the text stays in the row, the screen doesn't show it.
   When edited, the old text is written to ChannelMessageVersions. A reply thread is a single level: a reply points
   to its root (ParentMessageId), replies also take a number from the channel's order; the channel's unread count
   only counts the main stream (migration 0046). SearchText: the searched text (the same rule as the process
   search, normalized; the full-text index is on it). */
CREATE TABLE dbo.ChannelMessages (
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMessages_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelId       UNIQUEIDENTIFIER NOT NULL,
    Number          INT              NOT NULL,   -- the order within the channel
    ActorId         UNIQUEIDENTIFIER NOT NULL,   -- the writer (Actors)
    Body            NVARCHAR(MAX)    NOT NULL,
    IsDeleted       BIT              NOT NULL CONSTRAINT DF_ChanMessages_IsDeleted DEFAULT (0),
    CreatedAt       DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMessages_CreatedAt DEFAULT (SYSUTCDATETIME()),   -- sent
    UpdatedAt       DATETIME2(0)     NULL,   -- when the row last changed (NULL: never)
    ParentMessageId UNIQUEIDENTIFIER NULL,   -- the root of the reply thread; NULL = the channel's main stream
    PinnedAt        DATETIME2(0)     NULL,   -- pinned (NULL = not)
    SearchText      NVARCHAR(MAX)    NULL,   -- the searched text (normalized)
    CONSTRAINT PK_ChannelMessages PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMessages_Channel FOREIGN KEY (ChannelId) REFERENCES dbo.Channels (Id),
    CONSTRAINT FK_ChanMessages_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT FK_ChanMessages_Parent FOREIGN KEY (ParentMessageId) REFERENCES dbo.ChannelMessages (Id),
    CONSTRAINT UQ_ChanMessages_Number UNIQUE (ChannelId, Number),
    CONSTRAINT CK_ChanMessages_Number CHECK (Number > 0)
);
GO

CREATE INDEX IX_ChanMessages_Parent ON dbo.ChannelMessages (ParentMessageId) WHERE ParentMessageId IS NOT NULL;
GO

/* The old text of an edited message: each edit is a row (the text before it was changed and the moment it was
   changed). The editor is always the writer, it is not stored. The rows are written once and don't change. */
CREATE TABLE dbo.ChannelMessageVersions (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_ChanMsgVersions_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,
    Body             NVARCHAR(MAX)    NOT NULL,   -- the text before the edit
    CreatedAt        DATETIME2(0)     NOT NULL CONSTRAINT DF_ChanMsgVersions_CreatedAt DEFAULT (SYSUTCDATETIME()),   -- when the text was changed
    CONSTRAINT PK_ChannelMessageVersions PRIMARY KEY (Id),
    CONSTRAINT FK_ChanMsgVersions_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id)
);
GO

CREATE INDEX IX_ChanMsgVersions_Message ON dbo.ChannelMessageVersions (ChannelMessageId);
GO

/* A reaction given to a message: one row per person per emoji; when taken back, the row is deleted. The emoji is
   compared as binary (BIN2): under the default collations, different emojis can count as equal to each other. */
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

/* A message's attachments: a file belongs to a single message (like ProjectTicketFiles). Who uploaded it, when:
   in the file itself. */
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
   stored so that "the messages that mention me" and the @ count in the sidebar are found without scanning the text. */
CREATE TABLE dbo.ChannelMessageMentions (
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,
    UserId           UNIQUEIDENTIFIER NOT NULL,   -- the person mentioned
    CONSTRAINT PK_ChannelMessageMentions PRIMARY KEY (ChannelMessageId, UserId),
    CONSTRAINT FK_ChanMsgMentions_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id),
    CONSTRAINT FK_ChanMsgMentions_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
);
GO

CREATE INDEX IX_ChanMsgMentions_User ON dbo.ChannelMessageMentions (UserId);
GO

/* Meeting: linked by its card in the channel (ChannelMessageId) - the channel, the starter and the start time are
   read from the card. Id is the name of the room in LiveKit. EndedAt filled = ended (it stayed empty after the last
   person left). */
CREATE TABLE dbo.Meetings (
    Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Meetings_Id DEFAULT (NEWSEQUENTIALID()),
    ChannelMessageId UNIQUEIDENTIFIER NOT NULL,   -- the meeting's card (channel, starter, start time come from it)
    EndedAt          DATETIME2(0)     NULL,       -- ended (NULL = ongoing)
    UpdatedAt        DATETIME2(0)     NULL,       -- when the row last changed (NULL: never)
    CONSTRAINT PK_Meetings PRIMARY KEY (Id),
    CONSTRAINT FK_Meetings_Message FOREIGN KEY (ChannelMessageId) REFERENCES dbo.ChannelMessages (Id),
    CONSTRAINT UQ_Meetings_Message UNIQUE (ChannelMessageId)
);
GO

/* Every join is a row: who, when they joined, when they left (LeftAt NULL = inside). After the meeting ends, "who
   joined" is not anywhere else. */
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

/* Schema version: which migrations have been applied. A fresh install is at the
   latest version; an existing database is brought here with db/migrations. The API
   checks the expected version at startup. When a new migration is added, a row is
   also added here.                                                         */
/* Search index: full text on SearchText (an inverted index; no LIKE). The catalog
   is accent-insensitive, language 1055 (Turkish). If the full-text component is not
   installed, it is skipped with a warning (the search screen stays off); once it is
   installed, migration 0013 is run again. Full-text DDL doesn't run inside a transaction. */
IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
BEGIN
    EXEC (N'CREATE FULLTEXT CATALOG BpmSearch WITH ACCENT_SENSITIVITY = OFF');
    EXEC (N'CREATE FULLTEXT INDEX ON dbo.WorkflowSteps (SearchText LANGUAGE 1055) KEY INDEX PK_WorkflowSteps ON BpmSearch WITH CHANGE_TRACKING AUTO');
    EXEC (N'CREATE FULLTEXT INDEX ON dbo.ChannelMessages (SearchText LANGUAGE 1055) KEY INDEX PK_ChannelMessages ON BpmSearch WITH CHANGE_TRACKING AUTO');
END
ELSE
    PRINT N'WARNING: Full-Text Search is not installed on this server; the search index was not created and the search screen stays off.';
GO

CREATE TABLE dbo.SchemaVersions (
    Version   INT           NOT NULL,
    Name      NVARCHAR(200) NOT NULL,
    AppliedAt DATETIME2(0)  NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_SchemaVersions PRIMARY KEY (Version)
);
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES
    (1, N'Baseline (2026-09-29)'),
    (2, N'Process engine: fields, GUID rules on transitions, EndStatus'),
    (3, N'Template status: Draft / Published'),
    (4, N'Several assignees per step: TemplateWorkflowStepAssignees'),
    (5, N'No end step: End / EndStatus / Rejected removed'),
    (6, N'Action visibility: HideOnFirstVisit / HideOnRevisit'),
    (7, N'Table fields: ParentFieldId, DataType Table'),
    (8, N'Process data models: process schema, process.DataModels'),
    (9, N'Record choice field: DataType Reference'),
    (10, N'Process data migration log: process.DataMigrations'),
    (11, N'Request number: WorkflowInstances.RequestNumber'),
    (12, N'Design versions and step values: TemplateWorkflowVersions, WorkflowSteps.FieldValues'),
    (13, N'Search index: WorkflowSteps.SearchText full text'),
    (14, N'A version is the whole design; TemplateWorkflows.ActiveVersionId, WorkflowInstances.TemplateWorkflowVersionId'),
    (15, N'The active version on its own row: TemplateWorkflowVersions.IsActive'),
    (16, N'Step comment removed: WorkflowSteps.Comment'),
    (17, N'Process status: OnDesign / Active / Passive'),
    (18, N'Request numbers from 1: dbo.RequestNumbers START WITH 1'),
    (19, N'A person added to a running step: WorkflowStepAssignees'),
    (20, N'Permission rules: Permissions.TemplateWorkflowId, IsOpenByDefault; Name removed'),
    (21, N'Starting in the start step: TemplateWorkflowStepAssignees.IsExcluded, Everyone; workflow.start/view, page.* removed'),
    (22, N'Step delegation: WorkflowStepAssignees -> WorkflowStepDelegations'),
    (23, N'Administrator position; Permissions.IsOpenByDefault removed'),
    (24, N'Step watchers: TemplateWorkflowStepWatchers'),
    (25, N'Step timer: TimerMinutes/TimerActionId, TimerProblem, ActorType; DueHours/DueAt removed'),
    (26, N'Assignments: Assignments + Assignees; TemplateWorkflowStepAssignees/Watchers removed'),
    (27, N'Permissions in assignments: Permissions.AssignmentId; User/Position/DepartmentPermissions removed'),
    (28, N'Delegations in assignments: Delegations.AssignmentId, WorkflowSteps.DelegationAssignmentId; ToUserId and WorkflowStepDelegations removed'),
    (29, N'Action takers: Actors; WorkflowStepActions.UserId -> ActorId, ActorType removed'),
    (30, N'Scheduled starts: TemplateWorkflowSchedules; Actors.ActorType Schedule'),
    (31, N'Audit log: AuditLogs'),
    (32, N'Process groups: TemplateWorkflowGroups, TemplateWorkflows.GroupId'),
    (33, N'Files: Files; field type Files'),
    (34, N'Reports: TemplateWorkflows.IsReport'),
    (35, N'Background processes: TemplateWorkflows.IsBackground'),
    (36, N'Step type Approval removed: Task'),
    (37, N'Sub-processes: TemplateWorkflowRelations, WorkflowInstanceRelations'),
    (38, N'Sub-process link as one column: WorkflowInstances.ParentWorkflowStepId; WorkflowInstanceRelations removed'),
    (39, N'Soft-delete column IsDeleted: IsActive removed (the IsActive column of versions is separate and stays)'),
    (40, N'Row times: UpdatedAt in every table that can change; Permissions and TemplateWorkflowRelations CreatedAt'),
    (41, N'Work tracking 1: Projects, ProjectTickets and around them, Ticket definitions; Permissions.ProjectId'),
    (42, N'Work tracking 2: board and sprint - ProjectBoardColumns, ProjectBoardColumnStatuses, ProjectSprints; ProjectTickets sprint, rank, points'),
    (43, N'Work tracking 3: link, label, time, custom field tables; ProjectTickets estimate and watchers; WorkflowInstances.ProjectTicketId'),
    (44, N'Work tracking initial data: types, priorities, statuses, flow, link types; project.* permission codes'),
    (45, N'Chat 1: Channels, ChannelMembers, ChannelMessages, ChannelMessageVersions'),
    (46, N'Chat 2: reply threads, pinning, search text; ChannelMessageReactions, ChannelMessageFiles, ChannelMessageMentions'),
    (47, N'Chat 3: ChannelMembers.MutedAt (muting)'),
    (48, N'Chat 4: meetings - Meetings, MeetingParticipants'),
    (49, N'Work tracking notifications: ProjectTicketMentions, NotificationReads'),
    (50, N'Sign-in: Users.SecurityStamp, AuthenticatorKey, RecoveryCodes, PasswordHash NULL; Username removed; SignInEvents'),
    (51, N'Status: Users.Availability (Busy, Away; NULL = Available)'),
    (52, N'Push notifications: UserDevices'),
    (53, N'Profile photos: Users.PhotoFileId'),
    (54, N'Work tracking settings: TicketWorkflows.ProjectId (own workflows), ProjectFormerCodes, AssigneeType DepartmentTree'),
    (55, N'The assistant in the chat: ActorType Assistant, Channels.Kind Assistant');
GO
