# BPM Database Schema

Runs on SQL Server or PostgreSQL 18+, the customer's choice (`Database:Engine`; user decision 2026-11-02). Working
databases: `BPM` on `.\SQLEXPRESS`, `bpm` on the local PostgreSQL 18.

**The schema's single source is the EF model** (`BackEnd/App.Persistence/AppDbContext.cs` for the relationships,
`AppDbContextSchema.cs` for every length, named default, check, index and filter). Each database has its migrations
generated from it (`App.Persistence/Engines/<Engine>/Migrations`, `db/dev/add-migration.ps1`); the first one, `Baseline`,
is schema version 55 of the older SQL Server files and also brings the rows a database starts with
(`Engines/BaselineSql.cs`): the step timer and the assistant (Actors), the **permission catalog** (`Permissions`:
`admin`, `workflow.design`, `project.*`; a contract, not data: the code checks these codes, `PermissionCodes`, and a new
code comes with a migration), and work tracking's defaults.

Setup order:

1. **The API's first start** makes the database (or fills an empty one). While nobody is an administrator the sign-in
   page opens the **setup page**, where the **first administrator** is made: the person with their password (or the person of
   that e-mail moved there), the Administrator position too. Whoever opens it first can, so do it as soon as the site opens. Later ones are assigned from the application (Organization → drag to the position).
2. `sample-organization.sql` — (optional) a sample organization and permissions.
3. `sample-large-organization.sql` — (optional, after 2) 24 departments, 81 positions, 200 people (9 of them unassigned)
   for the scale test of the Organization screen; if it is run a second time, it fails and writes nothing.
4. `package-inventory.sql` — (optional) the inventory and trade package's process designs. It may run again: on a
   database that has the package it brings the package's rows to the current designs and a second run changes nothing.
   Every row goes by its fixed Id - added when missing; when there, given the package's values (a process's kind, a
   step's name, type and order, an action's step, name and order, a path's steps and action, a field's code, label, type,
   order and table, a step's field modes); the installation's stays (a process's name, menu group and state, who does a
   step - its list is written only with a new step -, timers, watchers, a field it removed, rows added in Design). What
   the package dropped is a section of its own, removed as the designer removes it: a field soft-deleted (`IsDeleted`),
   an action deleted only when no run took it, no saved version holds it and nothing in the design points to it (Count's
   old Reject stays on a database that had the package: its v1 holds it). A saved version never changes, so on such a
   database the run is followed by an API restart (the package's new processes get their v1) and Save version → "Save
   and use for new requests" for each of the others; the file's header has the steps. A run on SQL Server is not undone
   by a failing statement (no `XACT_ABORT` in SQL PostgreSQL also runs): fix the cause and run it again.
5. `sample-leave-request.sql` — (optional) the design of the sample process Leave Request; its code is
   `BackEnd/App.Processes/LeaveRequest` (bound by the fixed GUIDs), its tables and leave types come from that code at the
   API's start. It runs once; then restart the API, which makes the process's v1.

The three files are written once for both databases (names in double quotes, yes/no as `'0'` / `'1'`, fixed GUIDs):
`sqlcmd -I -b -i <file>` on SQL Server, `psql -v ON_ERROR_STOP=1 -f <file>` on PostgreSQL.

**Upgrading:** the API applies the migrations it has not applied yet at start (EF's `__EFMigrationsHistory`), each in one
transaction; a failure stops the start. A SQL Server database made before 2026-11-02 is taken over once at schema version
55 (`SqlServerTakeOver`: its UNIQUE constraints become unique indexes of the same name, `SchemaVersions` goes); one below
55 first takes `legacy/migrations` in order. `legacy/schema.sql` is the frozen version-55 schema, kept for the comments that
describe each table and column.

**The process engine (README decision 2):** on an action, **every matching transition** leaving that step with that action
is followed; the condition isn't in the database but in a C# method marked with the transition's GUID
(`App.Processes`), a transition without a rule is unconditional. If two paths match, two tasks open
(no join); if none matches, the branch ends there, as for an action without a path (2026-12-01; before, the action was
rejected). Among the `WorkflowSteps` rows
only a Task is a "task" (step types: Start, Task - `CK_TplWfSteps_StepType`; `Approval` was removed in migration 0036 because it worked exactly like Task — user decision 2026-10-12, the old steps and saved versions became Task; `Condition`, a step nobody worked on that only chose a path, was removed by the migration `RemoveConditionSteps`, 2026-12-01 - deleted completely, from the designs, every saved version and every process's rows); the first Start row is the start record. There is no end
step: an action without a path ends that branch. The engine writes the action, opens the targets of the matching paths,
and looks last: if no open task remains, the process is `Completed` (migration 0005;
`EndStatus`, `StepType = End` and `Status = Rejected` were removed). A path can go back to Start: the Start row
that path opens (`TemplateWorkflowTransitionId` filled) is the initiator's task; the process's first
Start row (`TemplateWorkflowTransitionId` NULL) is only the start record. Form values live in `FormData` by field GUID
(read them by name through the views of "Reading form data by name", below).
Record-picker field (`DataType = Reference`, migration 0009): a record picked from a table; its value
lives in `FormData` as `{ "id": "<record GUID>", "text": "<name at the moment it was picked>" }` (linked by Id,
the name is a snapshot of that moment and stays on the request even if the record changes later). The options come from the process's `[Lookup]` code;
when a table is dragged in the page designer, this code (`Fields/<Field>.cs`) is written once. It can't be a table column.
Date and date-and-time fields (`DataType = Date` / `DateTime`, migration `FieldDateTime` 2026-11-28 for the second): a Date's
value in `FormData` is a day, `"2026-11-28"`; a DateTime's a moment in UTC to the second, `"2026-11-28T06:30:00Z"` (typed and
shown in each person's own clock; process code gets a UTC `DateTime`). Either can be a table column.

Table field (`DataType = Table`, migration 0007): its columns are `TemplateWorkflowFields` rows too and
are linked to the table with `ParentFieldId` (tables don't nest, `CK_TplWfFields_TableTopLevel`); the code name
is unique at the top level and, separately, among each table's columns (`UQ_TplWfFields_ActiveCode`
now includes `ParentFieldId` too). Its value in `FormData` is an array of rows, each row column
GUID → value. The page layout isn't in the database but in `App.Processes/<Process>/Pages/<Name>/page.html`.

All Ids are `UNIQUEIDENTIFIER`. The PK default is `NEWSEQUENTIALID()`: it generates sequential GUIDs
and, unlike a random `NEWID()`, doesn't fragment the clustered index. Since the columns
aren't IDENTITY, the application layer can also generate its own GUID and send it
(the seed script does that).

## Naming

Design (flow skeleton) tables are in the **Template** family, running work in the **Instance/Step**
family:

| Concept | Table |
| --- | --- |
| Flow skeleton (design) | `TemplateWorkflows` |
| Skeleton steps | `TemplateWorkflowSteps` |
| Actions offered on a step (Approve/Reject...) | `TemplateWorkflowStepActions` |
| Transition rules between steps | `TemplateWorkflowTransitions` |
| A started run (example: "Amelia's leave request") | `WorkflowInstances` |
| Real running/completed steps | `WorkflowSteps` |
| The record of the action taken on a step | `WorkflowStepActions` |

### Push notifications (`UserDevices`)

User decision 2026-10-28, migration 0052 (the mobile app). One row per **push token** a phone's app was given by Apple (APNs, `Platform`
`iOS`) or Google (FCM, `Android`); `UQ_UserDevices_Token`: a phone signed in as someone else is that person's now. The app writes it
after every sign-in and start (`PUT api/Me/Devices`) and deletes it when it signs out (`DELETE api/Me/Devices/{token}`). Which rows count is
one rule (`Features/Push/PushTargets`): the person is not deleted, `StampHash` (SHA-256 of their `SecurityStamp` when written) still
matches - "Sign out everywhere" or a password change ends it - and `UpdatedAt` (or `CreatedAt`) is within `Auth:RefreshDays`; the
others are deleted while sending, and so is a token Apple or Google no longer knows. A push carries **no content** - only its kind and
ids; the phone fetches the text from the server as the person (who may read it is checked there). Without keys in `App_Data/push` nothing
is sent.

```sql
-- A person's phones
SELECT d.Platform, d.AppVersion, d.CreatedAt, d.UpdatedAt
FROM dbo.UserDevices d
WHERE d.UserId = @UserId
ORDER BY COALESCE(d.UpdatedAt, d.CreatedAt) DESC;
```

## Layers

- **Organization:** `Departments` (hierarchy + `ManagerUserId`), `Positions`
  (tied to a department; `ManagerPositionId` optional — the management chain runs
  through positions), `Users` (the sign-in name is `Email`; the password hash and the sign-in columns, see "Sign-in"). A user's department
  isn't stored separately, it is derived from their position (`Users.PositionId` →
  `Positions.DepartmentId`). A person has a single position. The phones that get their push notifications: `UserDevices` (see "Push
  notifications").
- **Assignments (migration 0026–0028):** the "who" lists have a single structure. `Assignments` is a list, `Assignees` its rows
  (person, position, department, department with its sub-departments (0054), department manager, initiator, initiator's
  manager, everyone; `IsExcluded = 1` = excluded).
  The place that needs the list keeps one GUID: `TemplateWorkflowSteps.AssignmentId` (who does it), `WatchAssignmentId` (who watches),
  `Permissions.AssignmentId` (who holds the permission, migration 0027), `Delegations.AssignmentId` (the delegates) and
  `WorkflowSteps.DelegationAssignmentId` (the list a running step has been handed to at that moment; both migration 0028).
- **Authorization:** a `Permissions` row is a rule (code + optional scope: a process or, in work tracking, a project); who holds it is in the rule's assignment.
- **Work tracking (migration 0041–0043):** projects and their tickets (`Projects`, `ProjectTickets`, …) and the shared ticket definitions (`TicketTypes`,
  `TicketStatuses`, `TicketWorkflows`, …). Separate from the process engine; person, permission, "who" list, actor and file are shared.
  Below, "Work tracking".
- **Design:** The flow skeleton. Steps and transitions link directly to the template.
- **Runtime:** Started runs and their steps. User actions
  are kept only here; the template tables never change.
- **Process data (the `process` schema, migration 0008):** the process's own business data
  (leave balance, line items, master data). Its tables aren't in the product's schema (the EF model) but made at API startup:
  every `[DataModel("<guid>")]` class in process code → `process.<Process>_<Model>`
  (`Id UNIQUEIDENTIFIER` PK + a NULL column per property). It only adds: a new table, a new
  column; deleting a column and changing a type or its NULL is a deliberate migration (the API logs a warning, and since
  2026-11-27 the page designer shows it under the table).
  `process.DataModels (ModelId, TableName, CreatedAt, UpdatedAt)` is the model GUID → table
  record; even if the class is renamed, the table stays the same. `dbo` belongs only to the core;
  process code doesn't write to `dbo`. A request's form values aren't here but in
  `WorkflowInstances.FormData`. The schema name isn't `proc`: it is a reserved word in T-SQL.
  **Relations and keys (SDK 1.7, migration 0010; written as in EF since SDK 1.17, 2026-11-27):** a `[References(typeof(X))]`
  Guid column, or a navigation's key column (`public LeaveType LeaveType` + `LeaveTypeId`, found by EF's naming) →
  a real FK (`FK_<Table>_<Column>`, the target is a model of the same process or a `dbo` product table; no cascade - a row
  others point to is never removed) + an index; a navigation or a list (`List<Leave>`) is never a column;
  `[Unique]` (on a column, or on the class with several columns) → a filtered unique index (`UQ_…`, NULLs
  aren't counted); `[Index]` → `IX_…`. Whether it is NULL comes from the C# type (`Guid?`/`string?` NULL, the others
  NOT NULL; `[Required]` forces it). Startup is three passes: tables/columns → the process's migration files →
  FKs/indexes. A migration file is `App.Processes/<Process>/Migrations/NNNN_name.sql` (embedded in the assembly,
  batches with `GO`, one transaction per file); which ones have run is
  in `process.DataMigrations (TemplateWorkflowId, FileName, AppliedAt)`.

## Core mechanisms

**Versions** (migration 0012 + 0014) — Save version (the designer) makes the whole design a new version:
`TemplateWorkflowVersions.Content` holds the steps, actions, paths, assignments, fields, step modes and
pages (each page once: the step's own page or the shared page; html + css) as JSON and
doesn't change. `Number` is the name people see (v1, v2…); if the design is the same as the last version, no new number is opened.
The (selected) version new requests will start on is marked on its own row: `IsActive` (migration 0015); a saved
version isn't selected automatically, the admin selects it. The filtered unique index
`UQ_TplWfVersions_Active` (`WHERE IsActive = 1`) guarantees at most one selected version per process. Whether the process takes new requests is a separate
decision, on the process's row (migration 0017): `TemplateWorkflows.Status` = `OnDesign` (never went live, no selected
version), `Active` (new requests start on the selected version), `Passive` (no new requests, the selected version is kept,
the running ones finish). There is no going back to OnDesign; the single place that changes the status is `DesignVersions.SetStateAsync`. A version points to the process (`TemplateWorkflowId`),
the process doesn't point to the version (0014's `TemplateWorkflows.ActiveVersionId` was removed because it made a cycle). A request
finishes on the version it started on: `WorkflowInstances.TemplateWorkflowVersionId` (NULL = a request from before versions,
runs on the live design). C# process code and `page.js` aren't versioned. A step, action or path used in a version
can't be deleted from the designer (runtime rows are linked to them with FKs).

**Step values** (migration 0012) — `WorkflowSteps.FieldValues` are the values of the fields visible on that step
after the handlers (field GUID → value; a field that was visible but left empty is `null`), `SearchText`
is the text to search (only field values; no step comment, `WorkflowSteps.Comment` was removed with migration 0016; I/İ/ı/i are folded into one letter, a date also as `dd.MM.yyyy`). On old
rows both are NULL: the page opens "approximately" with the current design and doesn't get into search.

```sql
-- A request's version and the values of its submitted steps
SELECT i.RequestNumber, v.Number AS Version, ts.Name, s.FieldValues
FROM dbo.WorkflowInstances i
LEFT JOIN dbo.TemplateWorkflowVersions v ON v.Id = i.TemplateWorkflowVersionId
JOIN dbo.WorkflowSteps s ON s.WorkflowInstanceId = i.Id
JOIN dbo.TemplateWorkflowSteps ts ON ts.Id = s.TemplateWorkflowStepId
WHERE i.RequestNumber = 1
ORDER BY s.CreatedAt;

-- The active version of the processes
SELECT t.Name, v.Number AS ActiveVersion
FROM dbo.TemplateWorkflows t
LEFT JOIN dbo.TemplateWorkflowVersions v ON v.TemplateWorkflowId = t.Id AND v.IsActive = 1;
```

**Search index** (migration 0013) — a full-text index on `SearchText` (catalog `BpmSearch`, accent
insensitive, language 1055), `IX_WfSteps_CreatedAt` for ordering. If the full-text component isn't installed, the index
is skipped with a warning; once the component is installed, 0013 is run again (each of its steps is idempotent; it isn't a single transaction
because full-text DDL doesn't run inside a transaction). The application's query is
`App.Persistence/Engines/SqlServer/SqlServerArchiveSearch.cs`; the measurement is `db/dev/search-benchmark.sql` (test DB only).

**Assignment resolution** — whom a step is visible to isn't stored separately. The step's targets are in its assignment
(`TemplateWorkflowSteps.AssignmentId` → `Assignees`, migration 0026; before that they were in the `TemplateWorkflowStepAssignees` table,
the rows were moved with the same Ids). Each row's `AssigneeType` (`User`, `Position`, `Department`, `DepartmentTree`,
`DepartmentManager`, `InitiatorManager`, `Initiator`, `Everyone`) says which Id column is filled (`CK_Assignees_Target`).
`Department` covers the department alone, `DepartmentTree` (0054, user decision 2026-10-30: "only if wanted") the
department and every sub-department below it (`ParentDepartmentId`), resolved at query time like the rest; the same target
can't be added to the same list twice (`UQ_Assignees_Target`). Everyone who matches **any** of the targets sees the task, the people of an excluded
(`IsExcluded = 1`) row are taken out, the first action closes the step; a step without an assignment is unassigned. When the list
becomes empty its assignment is deleted too (`AssignmentId = NULL`); an assignment belongs only to the single place that holds it. The rules are
evaluated live on every query (the "tasks visible to me" query below). Of the people who match the rule, the one who actually does the work
is in `WorkflowStepActions.ActorId` (if it is a person, the same GUID as Users.Id); it isn't kept separately on the step side.

**Actions** — which options are offered on a step is defined in the design with
`TemplateWorkflowStepActions.ActionName` (e.g. Approve/Reject).
When the user picks one, a single row is written to `WorkflowStepActions` (which
action, who, when) and `WorkflowSteps.WorkflowStepActionId` is linked to that
row — **one action is taken on a step**. Who took the action and when
lives only in this row; it isn't kept separately on the step side. The step's status isn't
a separate column either: if `WorkflowStepActionId` is NULL it is waiting, if it is filled it is
completed (which action completed it is in the linked row). Cancellation is kept at the instance
level (`WorkflowInstances.Status`).

**Request number** (migration 0011) — `WorkflowInstances.RequestNumber BIGINT`, digits only,
unique (`UQ_WfInstances_RequestNumber`). The database generates it: the column default is
`NEXT VALUE FOR dbo.RequestNumbers` (SEQUENCE, from 1 — migration 0018; before that it was 100001 —, `NO CACHE`); the application doesn't send
a value, EF reads it back after the insert. There can be gaps (a rolled-back transaction uses up
the number): the number is an identity, not an order. The migration numbered the existing requests in `StartedAt` order
and started the SEQUENCE at one more than the largest number. Finding one:
`SELECT * FROM dbo.WorkflowInstances WHERE RequestNumber = 1` (in the application
`GET api/Requests/1`, `instance.html?no=1`).

**Branching** — a `TemplateWorkflowTransitions` row links to the action that triggers the transition
with `TemplateWorkflowStepActionId` (no fixed enum; if "Approve" is picked,
go to this step). If this column is NULL, it is an automatic transition that needs no action
(leaving a Start step that has no actions). A transition may lead back to the step it leaves when an action takes it - that
step opens again, a new row, as a revisit (2026-12-01) - but an automatic one may not (`CK_TplWfTransitions_NoAutoLoop`:
`FromStepId <> ToStepId OR TemplateWorkflowStepActionId IS NOT NULL`; it was `CK_TplWfTransitions_NoSelfLoop`, every
transition). There can be several transition rows for the same step + the same action;
there is no order, the engine follows **every matching transition** (a separate task at each
target; if none matches, the branch ends there and the process is `Completed` once no task is open). The condition doesn't live in the database:
it is a C# method marked with the transition's GUID (`App.Processes`,
`[Transition("<transition-id>")]`); a transition without a method is unconditional. Example: "if Approve
was picked and the leave is > 5 days, to GM approval, otherwise to HR approval" = two transitions from the same action,
each with a condition that excludes the other.

**Timer** (migration 0025; the old "Time limit" `DueHours`/`DueAt` was removed) — on a Task step,
`TemplateWorkflowSteps.TimerMinutes` + `TimerActionId` (both filled or both empty, `CK_TplWfSteps_Timer`; the action is
the step's own action, the FK with `ALTER` — circular): if the step waits this long, the action is taken automatically. The moment it fires
isn't stored: the row's `CreatedAt` + the minutes (from the process's own version; the code is in one place, `StepTimer.FiresAt`) - on the clock, or
in the business calendar's working time: `TimerCounts` (`'Clock'` default / `'WorkingTime'`, `CK_TplWfSteps_TimerCounts`, migration
`TimerCountsAndDayOff`, 2026-11-15). If the timer
can't take it, the reason is written to `WorkflowSteps.TimerProblem` and it doesn't try again. The runner: `TimerRunner` inside the API
(on every server, once a minute; `IStepTimers.DueAsync` reads the waiting steps once per version). The same task isn't taken
twice: EF treats `WorkflowStepActionId` as a concurrency token (`UPDATE … WHERE WorkflowStepActionId IS NULL`). Who took the action: `WorkflowStepActions.ActorId` → `Actors` (below);
the timer is the single Timer actor.

**Audit log** (migration 0031) — `AuditLogs` (ActorId → Actors, CreatedAt `datetime2(3)`, TableName, RowId, Operation
`Added`/`Modified`/`Deleted`, Changes JSON `{"Column": [old, new]}`): every change in the management tables (process design, `Assignments`/`Assignees`,
`Permissions`, `Departments`/`Positions`/`Users`, `Delegations`) is written in the change's own save. The rows of one save
operation carry the same `CreatedAt` (group = ActorId + CreatedAt). `TR_AuditLogs_NoUpdate` rejects UPDATE; deletion only
through the retention period (`Audit:RetentionDays`). Values as they are (enterprise product, no masking); `PasswordHash` and a version's `Content` aren't written.

```sql
-- A record's history
SELECT a.CreatedAt, u.FirstName + N' ' + u.LastName AS Who, a.Operation, a.Changes
FROM dbo.AuditLogs a LEFT JOIN dbo.Users u ON u.Id = a.ActorId
WHERE a.TableName = N'TemplateWorkflowSteps' AND a.RowId = @StepId
ORDER BY a.CreatedAt;
```

**Scheduled start** (migration 0030) — `TemplateWorkflowSchedules`: a process starting on its own, on someone's behalf.
Id = `Actors.Id` (ActorType `Schedule`; the Start action of a process it started points to it), `TemplateWorkflowStepActionId` is the Start step's
action (the process and the step derive from it), `OnBehalfOfUserId` the initiator (must be on the Start list), `Repeat` Once/Daily/Weekly/Monthly
(`CK_TplWfSchedules_Repeat`), `StartsAt` the first run (UTC; the hour, the day of the week, the day of the month come from here - on the business
calendar's clock), `OnNonWorkingDay` (`'Run'` default / `'NextWorkday'` / `'Skip'`, `CK_TplWfSchedules_OnNonWorkingDay`, 2026-11-15: a run on a day
that is not a working day), `Problem` the reason if it couldn't start (if filled,
it stops). The last run isn't stored: `SELECT MAX(CreatedAt) FROM WorkflowStepActions WHERE ActorId = <schedule>`; the next one is calculated. When a schedule
is deleted, its actor stays if it started a process.

**Action takers** (migration 0029; user decision 2026-10-07; `Schedule` 0030, `Assistant` 0055: one row with a fixed Id, the writer of the assistant's answers in the chat) — `Actors` (Id, ActorType `User` | `Timer`, CreatedAt;
`CK_Actors_Type`, a single Timer: the filtered unique index `UQ_Actors_OneTimer`): everything that can take an action, once. A person's row
is the same GUID as `Users.Id` (`FK_Users_Actor`; `Users.Id` has no default of its own, the number comes from Actors: first
a `User` row in Actors, then Users with the same Id). `WorkflowStepActions.ActorId` links here and is always filled
(`IX_WfStepActions_Actor`). The table grows with actors, not with actions; the name and other information live in the actor's own table
(a person's name is in Users). Later an external system (`ApiClient`) and scheduled start (`Schedule`) come as one kind each + their own table.
Between 0025–0028 the action row had `ActorType` + a nullable `UserId`; the user rejected it as "two kinds of data in the same
table" and "who did it must not be empty", and a fake system user wasn't chosen either because it would pollute the people lists and the customer's
code.

**Delegation** (a list since migration 0028) — `Delegations` (FromUserId, `AssignmentId` → `Assignees`, StartDate, EndDate,
IsDeleted): within the date range, the people the list reaches (person, position, department; "–" excluded) also do the tasks of
`FromUserId`; a person isn't their own delegate even if they are on the list, no chains. It used to be a single person (`ToUserId`, `CK_Delegations_NotSelf`);
0028 moved every delegation to a one-person list. The engine also adds the delegation rules to the "tasks visible to me" query.
Whoever actually does the work stays in `WorkflowStepActions.ActorId` in every case.

**Step watchers** (migration 0024; since 0026 `TemplateWorkflowSteps.WatchAssignmentId` → `Assignees`) — the same target
format as an assignment (except Everyone), people who don't do the step but follow it. The people aren't stored, they are resolved in the query (the assignment
resolver). While the step is waiting, it is listed on the watcher's home page; if the process has reached that step, they see the process.

**Step-level delegation** (migration 0019; since 0028 `WorkflowSteps.DelegationAssignmentId` → `Assignees`, before that it was
the `WorkflowStepDelegations` table, the rows were moved with the same Ids) — the list a waiting running step has been handed to at that moment
(person, position, department; "–" excluded; the assignment is in the design). The list's people are **added** to the targets in the design, they don't
replace them; delegation applies to them too. While the step is waiting the list changes (deleted when it becomes empty), after the step is done it stays
("why could this person do it"). A dated delegation stays in `Delegations`; this list is only for a single running step.

**Permission resolution** (migration 0020, 0027) — a `Permissions` row is a **rule**: code + an optional process
(`TemplateWorkflowId`, NULL = a general rule; `UNIQUE (Code, TemplateWorkflowId)`, when the process is deleted its rule goes too).
Who holds it is the rule's assignment (`Permissions.AssignmentId` → `Assignees`; NULL = no one): person, position or department
rows; an `IsExcluded = 1` row **takes the permission away** from those people **and always wins** ("give it to Software, take it from Amelia" =
Software + Amelia `IsExcluded = 1`). A department covers those whose position is in that department (not its sub-departments);
a `DepartmentTree` row covers the sub-departments too, an `Everyone` row everyone (0054). The row shown for a person is the most
specific: person, position, department, department with its sub-departments, everyone. The effective
decision: the admin has every permission; for a process, the process's own rule first, otherwise the general rule; those on the list who aren't
excluded have the permission, the others don't. **Admin** = the person in the single position on the `admin` rule's assignment (Administrator,
migration 0023); the setup script opens the position and puts the first person there. Since 0021 there are only `admin` and
`workflow.design`. Until 0027 the rows were in three tables (`UserPermissions` / `PositionPermissions` /
`DepartmentPermissions`, `IsGranted`; the most specific level won); 0027 moved them to the rule's assignment with `IsExcluded = 1 - IsGranted`
and deleted the tables.

**Who starts** (migration 0021) — not a permission but the assignment of the process's Start step
(`TemplateWorkflowSteps.AssignmentId` → `Assignees`): `Everyone` (without an Id), `Department`, `Position`, `User`,
`DepartmentManager`; the people of a row with `IsExcluded = 1` are taken off the list ("everyone may start it, Ali may not" =
`Everyone` + Ali `IsExcluded = 1`). `IsExcluded` means the same on other steps too. 0021 moved every process's
`workflow.start` rule of that day (its own rule, otherwise the general rule) to the Start step: if it was open to everyone, `Everyone`,
`IsGranted = 1` rows as targets, `IsGranted = 0` rows as excluded targets. **Who sees:** not stored; the participants
(the initiator, those who acted, those who can act now) and everyone above them in their positions' `ManagerPositionId` chain, plus
`admin`. A manual check (a process's start list):

```sql
SELECT t.Name, a.AssigneeType, a.IsExcluded, COALESCE(u.FirstName + N' ' + u.LastName, p.Name, d.Name) AS Target
FROM dbo.TemplateWorkflowSteps s
JOIN dbo.Assignees a         ON a.AssignmentId = s.AssignmentId
JOIN dbo.TemplateWorkflows t ON t.Id = s.TemplateWorkflowId
LEFT JOIN dbo.Users u       ON u.Id = a.UserId
LEFT JOIN dbo.Positions p   ON p.Id = a.PositionId
LEFT JOIN dbo.Departments d ON d.Id = a.DepartmentId
WHERE s.StepType = N'Start'
ORDER BY t.Name, a.IsExcluded;
```

**Organization chart and placement** — the chart has a single root:
the department with `Departments.IsRoot = 1` (General Management). The filtered unique index `UQ_Departments_Root`
blocks a second root, `CK_Departments_RootHasNoParent` blocks the root from having a parent
department; the root can't be deleted or removed from the chart. Whether a record is
in the chart **isn't stored, it is derived** (there is deliberately no separate `IsInChart`
column): a department is in the chart if it is the root or its `ParentDepartmentId` is filled, a position
if its `DepartmentId` is filled (it can be `NULL`), a person if their `PositionId` is filled.
The application keeps this consistent: the parent department, the department and the manager position must always be
a record in the chart; removing from the chart (not deleting) empties the record —
the department's sub-departments are attached to its parent, its positions leave; the position's
people lose their position, the positions under it are attached to its manager.
So nothing is left under any record outside the chart.

```sql
-- Active records that aren't in the chart (waiting in the list to be placed)
SELECT 'Department' AS Kind, Name FROM dbo.Departments
 WHERE IsDeleted = 0 AND IsRoot = 0 AND ParentDepartmentId IS NULL
UNION ALL SELECT 'Position', Name FROM dbo.Positions WHERE IsDeleted = 0 AND DepartmentId IS NULL
UNION ALL SELECT 'User', FirstName + N' ' + LastName FROM dbo.Users WHERE IsDeleted = 0 AND PositionId IS NULL;
```

**Deletion and name uniqueness** — departments, positions and people aren't
physically deleted; they are soft-deleted with `IsDeleted = 1`, because past processes (initiator,
the one who took the action) keep looking at these rows. Active department and position
names are unique: `UQ_Departments_ActiveName` and `UQ_Positions_ActiveName`
are filtered unique indexes covering only the `IsDeleted = 0` rows; because of the collation
(SQL Server's default, PostgreSQL's `ci`) they are case insensitive; the name of a record
made passive can be reused. On SQL Server every session that writes to tables with a filtered index
needs `QUOTED_IDENTIFIER ON`: it is already on in application connections;
since it is off by default in sqlcmd, the sample data scripts and ad-hoc queries run with `sqlcmd -I`. For a person,
the e-mail and the user name are unique (passive ones included). A deletion is rejected while the record is still
in use: an active position / sub-department in a department, a person / a linked position in a position,
a person who is a department manager, or who is picked as the responsible person on an active template
step. A deleted record can be restored (`IsDeleted = 0`);
a restored record returns to the list, not to the chart, that is, its placement is emptied.

### Reading form data by name (`WorkflowInstanceValues`, `WorkflowStepValues`, `WorkflowInstanceTableValues`)

Owner's decision 2026-12-02, migration `FormValueViews`: form values stay stored by field GUID (README decision 8 - a code
is free again after its field is deleted, and storing by name would spread through the code and break the customers' process
code), and three plain views show every value with its field's code and label, for whoever looks at the data or writes a
report in SQL. They are read only and not in the EF model; the product's API neither uses nor exposes them. Access is the
database's own: like the tables they read, they show every process's values (grant them as you grant those tables).

| View | One row per | Columns |
| --- | --- | --- |
| `WorkflowInstanceValues` | top-level field value of a process (`WorkflowInstances.FormData`) | `WorkflowInstanceId`, `RequestNumber`, `TemplateWorkflowId`, `FieldId`, `Code`, `Label`, `DataType`, `IsDeleted`, `Value` |
| `WorkflowStepValues` | field value in a done step's own copy (`WorkflowSteps.FieldValues`, "Step values" above) | `WorkflowStepId`, `WorkflowInstanceId`, `RequestNumber`, `TemplateWorkflowId`, `TemplateWorkflowStepId`, `StepName` (the design's), `FieldId`, `Code`, `Label`, `DataType`, `IsDeleted`, `Value` |
| `WorkflowInstanceTableValues` | cell of a Table field's rows | `WorkflowInstanceId`, `RequestNumber`, `TemplateWorkflowId`, `TableFieldId`, `TableCode`, `RowNumber` (from 1), `FieldId`, `Code`, `Label`, `DataType`, `IsDeleted` (the column's), `Value` |

`Value` is text (`nvarchar(max)` / `text`, compared as the tables compare text) and reads the same on both databases: a
string without its quotes, a number as written (`12.50`), `true` / `false`, a JSON null as NULL (a field shown on a step and
left empty), an object or array as its JSON text as stored - a Reference `{"id":"...","text":"..."}` (its name: SQL Server
`JSON_VALUE("Value", '$.text')`, PostgreSQL `JSON_VALUE("Value"::json, '$.text')`), a Table's rows (cell by cell in
`WorkflowInstanceTableValues`), Files `[{"id":"...","name":"..."}]`. A Date is `2026-12-02`, a DateTime a UTC moment
`2026-12-02T06:30:00Z`. A key that is no field's Id is left out (none in practice: a field's Id is never reused and a field
is only soft-deleted); a deleted field's value still shows, with `IsDeleted` true. Code and label are today's, the value as
stored. The views read the JSON at every query (no index on a value): right for looking and for reports in SQL; the real
path for business reports stays the tables a process writes (`docs/processes/writing-to-a-table.md`). SQL Server needs
compatibility level 130 for `OPENJSON` (the migrations used it before); PostgreSQL reads the text as `json`, which keeps an
object as it was stored, as SQL Server does. **A migration that changes or drops a column the views read** (their type, a
length, the collation) drops the views first and makes them again: PostgreSQL refuses the change while a view uses the
column, SQL Server would keep the old type or fail when the view is read.

```sql
-- One process's values
SELECT v."Code", v."Label", v."Value"
FROM "WorkflowInstanceValues" v
WHERE v."RequestNumber" = 84 AND v."IsDeleted" = '0'
ORDER BY v."Code";

-- Three fields side by side, one row per process
SELECT v."RequestNumber",
    MAX(CASE WHEN v."Code" = 'LeaveDate' THEN v."Value" END) AS "LeaveDate",
    MAX(CASE WHEN v."Code" = 'LeaveEndDate' THEN v."Value" END) AS "LeaveEndDate",
    MAX(CASE WHEN v."Code" = 'DayCount' THEN v."Value" END) AS "DayCount"
FROM "WorkflowInstanceValues" v
JOIN "TemplateWorkflows" t ON t."Id" = v."TemplateWorkflowId"
WHERE t."Name" = 'Leave request' AND v."IsDeleted" = '0'
GROUP BY v."RequestNumber"
ORDER BY v."RequestNumber";

-- What each done step of a process kept, in the order they were done
SELECT s."StepName", w."CreatedAt", s."Code", s."Value"
FROM "WorkflowStepValues" s
JOIN "WorkflowSteps" w ON w."Id" = s."WorkflowStepId"
WHERE s."RequestNumber" = 84
ORDER BY w."CreatedAt", s."Code";

-- A Table field's rows, cell by cell
SELECT c."RowNumber", c."Code", c."Value"
FROM "WorkflowInstanceTableValues" c
WHERE c."RequestNumber" = 72 AND c."TableCode" = 'Suppliers'
ORDER BY c."RowNumber", c."Code";
```

On SQL Server run them with `sqlcmd -I` (or SSMS): the names are in double quotes.

### Reports (`TemplateWorkflows.IsReport`)

A report is a single-step process: it has only a start step, isn't started, leaves no record in `WorkflowInstances`; it opens from the
menu, the lists on its page are filled by commands and can be downloaded. The flag is given at creation and doesn't change later.
A report that is a background process too (`IsReport = 1` and `IsBackground = 1`, allowed since migration `ReportsOpenedFromARow`,
2026-11-25) is not in the menu: it opens only from a list's row button (`[RowAction]`), e.g. the package's "Item history".

### Background processes (`TemplateWorkflows.IsBackground`)

A process that isn't shown on screen: it doesn't appear in the menu or in the "Start new process" window; it starts in the background (a scheduled start
on the Start step, or the API: `POST api/Processes/{id}/Instances`). Its tasks, records, Design and Process monitor
work like any process. The flag is given at creation and doesn't change later. It could not be a report at the same time
(`CK_TplWorkflows_Kind`, migration 0035) until migration `ReportsOpenedFromARow` (2026-11-25) dropped that check: a report with it is
opened only from a row button (above).

### Files (`Files`)

Only the information of an uploaded file: the SHA-256 hash of the content (its name in the file store), size, the type found from the first bytes,
the name given at upload, the uploading actor. The content isn't in the database but in a folder on the server (`Files:Path`); the same content
is stored once, the `Files` row is separate for each upload. Whom the file belongs to isn't here: the owner keeps it in its own link
table (e.g. `process.ItemFile`: item, file, kind — image / document —, order; the first image is the main image). The database and the files
folder are backed up together. The value of the form field type `Files` lives in `FormData` as `[{ "id", "name" }]`; it
holds any file but one that runs (2026-11-20). Taking a file out of a form removes only that reference - the `Files` row and
its content stay; nothing deletes a file no record refers to (user decision 2026-11-20). Only chat retention and a replaced
profile picture delete files (the row, and the content with the last row that has it). Administration → Files → Check files
reads every row's content and reports the missing or changed ones.

**A person's picture (migration 0053, user decision 2026-10-29):** `Users.PhotoFileId` → `Files` (`FK_Users_PhotoFile`,
`IX_Users_PhotoFile`; NULL = no picture, the person's initials). Set and removed only by the person on their Profile (web and
phone); the file is one they uploaded. Read only through a lasting signed link (`api/Files/photo/{token}`) that serves a file
while it is someone's picture; a replaced picture's file is deleted when nothing else uses it. Every screen draws the avatars from
one list, `GET api/People/Photos`.

```sql
-- Who has a picture, and its file
SELECT u.FirstName, u.LastName, f.FileName, f.Size, f.CreatedAt
FROM dbo.Users u JOIN dbo.Files f ON f.Id = u.PhotoFileId
WHERE u.IsDeleted = 0;
```

### Menu groups (`TemplateWorkflowGroups`)

The single level under Processes in the menu (Products, Buying, Sales…). The group's name and order are on its own row; a process
links to a group with `TemplateWorkflows.GroupId` (NULL = no group). A group that has processes can't be deleted. Not part of the version (a live setting).

### Soft delete (`IsDeleted`)

User decision 2026-10-12, migration 0039 (core) + module migration `0011_is_deleted.sql` (inventory package). The column that holds the "is it deleted"
information is named **`IsDeleted`** in every table (`BIT NOT NULL`, default 0; 1 = deleted). The row isn't deleted: past records keep
pointing to it, lists and pickers show only the ones with `IsDeleted = 0`. The old name `IsActive` (1 = in use) was removed because it got confused with the process
status Active / Passive; the value was moved inverted.

| Schema | Tables |
|---|---|
| `dbo` | `Departments`, `Positions`, `Users`, `TemplateWorkflows`, `TemplateWorkflowFields`, `Delegations` · work tracking (0041, 0043): `Projects`, `ProjectTickets`, `ProjectTicketComments`, `ProjectLabels`, `TicketTypes`, `TicketPriorities`, `TicketStatuses`, `TicketWorkflows`, `TicketLinkTypes`, `TicketFields`, `TicketFieldOptions` |
| `process` (inventory package) | `Item`, `Company`, `SupplierPrice` (`PurchaseQuote` until 2026-10-26), `Warehouse` |

The "unique among the non-deleted rows" rule is a filtered unique index (`... WHERE IsDeleted = 0`; the names didn't change:
`UQ_Departments_ActiveName`, `UQ_Positions_ActiveName`, `UQ_TplWfFields_ActiveCode`, `UQ_Item_ActiveCode`, `UQ_Company_ActiveCode`, `UQ_Warehouse_ActiveName`).
In work tracking: `UQ_Projects_ActiveName`, `UQ_TicketTypes_ActiveName`, `UQ_TicketPriorities_ActiveName`, `UQ_TicketStatuses_ActiveName`,
`UQ_TicketWorkflows_ActiveName`, `UQ_ProjLabels_ActiveName` (within a project), `UQ_TicketLinkTypes_ActiveOutwardName`,
`UQ_TicketFields_ActiveName`, `UQ_TicketFieldOptions_ActiveName` (within a field) (`Projects.Code`, on the other hand, is unique without a filter: a deleted
project's code isn't given again).
**`TemplateWorkflowVersions.IsActive` isn't deletion** (the selected version new processes start on); that column stays. For process code
the `IsActive` property in the SDK stays too (the SDK only grows) and is computed from `IsDeleted`; new code reads `IsDeleted` (SDK 1.16).
A supplier price (`SupplierPrice`, old name `PurchaseQuote`) is removed with the **Remove** button in the Prices report: the Quote note form opens with "Remove from use" checked,
the note says why it was removed; a removed quote doesn't show in the list and doesn't give a price to an order, the old orders tied to it stay.

### A row's own timestamps (`CreatedAt`, `UpdatedAt`)

User decision 2026-10-12, migration 0040 (core) + module migration `0012_row_times.sql` (inventory package). When a row was
created and when it last changed is written **in its own table**; it is known without looking at the audit log (user: "think as if there were
no logs").

- **`UpdatedAt`** (`DATETIME2(0) NULL`; NULL = never changed): present in every table whose rows change in place, or **can change**.
- **`CreatedAt`** (`DATETIME2(0) NOT NULL`): present if the row's creation time can't be read from another column or from the process record it is tied to.
  Three keep milliseconds (`DATETIME2(3)` / `timestamp(3)`) because rows are ordered by them and two can come in the same
  second: `AuditLogs` (one save = one instant), `WorkflowSteps` (a return to a step, `IsRevisit`) and `SignInEvents` (the
  lockout rule) — the last two since `StepAndSignInMilliseconds` (2026-11-03, found by the tests).

| Schema | Tables with `UpdatedAt` |
|---|---|
| `dbo` | `Departments`, `Positions`, `Users`, `TemplateWorkflows` (already had it) · `Permissions`, `TemplateWorkflowGroups`, `TemplateWorkflowSteps`, `TemplateWorkflowStepActions`, `TemplateWorkflowSchedules`, `TemplateWorkflowTransitions`, `TemplateWorkflowFields`, `TemplateWorkflowStepFields`, `TemplateWorkflowVersions`, `Assignees`, `WorkflowInstances`, `WorkflowSteps`, `Delegations` (0040) · `Projects`, `ProjectTickets`, `ProjectTicketTypes`, `ProjectTicketComments`, `TicketTypes`, `TicketPriorities`, `TicketStatuses`, `TicketWorkflows`, `TicketWorkflowTransitions` (0041) · `ProjectSprints`, `ProjectBoardColumns`, `ProjectBoardColumnStatuses` (0042) · `ProjectLabels`, `ProjectTicketWorklogs`, `ProjectTicketTypeFields`, `ProjectTicketFieldValues`, `TicketLinkTypes`, `TicketFields`, `TicketFieldOptions` (0043) · `BusinessCalendars`, `BusinessCalendarHolidays` (`BusinessCalendar`, 2026-11-15) · `CodeItems` (`CodeHost`, 2026-12-10) |
| `process` (inventory package) | `Item`, `Company`, `Warehouse`, `WarehouseType`, `UnitOfMeasure`, `Brand`, `ItemLot`, `Repair`, `RepairFault`, `RepairPart`, `RepairReason`, `ProductionLog`, `ItemUnitConversion`, `ItemBarcode`, `TaxRate`, `PriceList`, `ItemPrice`, `ItemReorderLevel`, `Address`, `StockTransfer`, `StockTransferLine`, `Stock`, `ItemRecipe`, `ItemRecipeLine`, `ItemAlternate`, `SupplierItem`, `ItemFile`, `SupplierPrice`, `ProductionItem`, `Country`, `Currency`, `Contact`, `CompanyContact`, `CompanyAddress`, `Lead`, `LeadSource`, `Opportunity`, `OpportunityStage`, `OpportunityLostReason`, `ActivityType`, `CompanyActivity`, `Purchase`, `PurchaseLine`, `Sale`, `SaleLine` (0026–0029) |

The ones **without** `UpdatedAt` are tables written once that don't change: `Actors`, `Assignments`, `WorkflowStepActions`, `Files`,
`AuditLogs`, `TemplateWorkflowRelations`, `process.DataMigrations`, `ProjectTicketFiles`, `ProjectTicketChanges`,
`ProjectTicketChangeItems`, `ProjectTicketLinks`, `ProjectTicketLabels`, `ProjectTicketMentions` (0049), `SignInEvents` (0050),
`BusinessCalendarHours` (the week is saved whole, its rows replaced); `UserDevices` (0052) has
`UpdatedAt`: the app writes the whole row on every registration, so it says when the phone last proved it is signed in; `NotificationReads`
(0049) changes in place but carries no `UpdatedAt` — its only changing value is `ReadAt`, the two would always be the same (an exception with the user's approval);
in the package `SupplierPriceNote`, `Production`,
`ProductionRelation`, `ItemLotDelivery`, `PurchaseReceipt`, `SaleDelivery`, `OpportunityStageChange` (`Purchase`, `Sale` and
their lines have carried `UpdatedAt` since 2026-10-26: they change in the quote phase). 0040 also added `CreatedAt` to the `Permissions` and
`TemplateWorkflowRelations` tables, which had no creation time (the migration's moment on existing rows); in the package it came to `Item` and `Company` too (`Warehouse`, opened later, carries both too).
In `WorkflowInstances` the creation time is `StartedAt`; in the package's tables tied to a process record it is read from that record.

**Who fills them (one place):** in the core tables `App.Persistence/Interceptors/TimestampInterceptor` — at save time it writes the `Updatedat`
of every changed entity, and the `Createdat` of a new row that didn't set it; services don't write them by hand. In process tables
the data set of `ProcessDataStore` (SDK 1.16): if the model has `DateTime CreatedAt`, it writes it on insert, if it has `DateTime? UpdatedAt`, on every
update; an update doesn't change `CreatedAt`. SQL run by hand doesn't fill these columns. The sign-in
columns of `Users` (password, stamp, two-step sign-in) are written directly (`SignInStore`, `ExecuteUpdate`): they don't change the person's
`UpdatedAt` and don't go into the audit log — the event is in `SignInEvents`.

### Sub-processes (`TemplateWorkflowRelations`, `WorkflowInstances.ParentWorkflowStepId`)

User decision 2026-10-12, migration 0037 + 0038. A step can start other processes and wait for them to finish.

- **Design — a many-to-many table** `TemplateWorkflowRelations` (`ParentTemplateWorkflowStepId` → `TemplateWorkflowSteps`,
  `ChildTemplateWorkflowId` → `TemplateWorkflows`): "this step starts that process". A step can start several different processes;
  a process can also start itself (Produce → Produce), no rule against it. The same pair once (`UQ_TplWfRelations_Pair`).
- **Runtime — a single column** `WorkflowInstances.ParentWorkflowStepId` (NULL = not a sub-process; → `WorkflowSteps`): the sub-process's row
  points to the step that started it. A parent process always starts a new process, it isn't attached to a running process; this is why every sub-process
  has a single parent (one-to-many). The many-to-many table `WorkflowInstanceRelations` written in 0037 was removed on the same day in 0038.
  Because the two tables point to each other, the FK is added with `ALTER` (`FK_WfInstances_ParentStep`).

Two choices of the parent's design (2026-11-15, migration `SubProcessesDone`): **`TemplateWorkflowRelations.StartActionId`**
(→ `TemplateWorkflowStepActions`, `FK_TplWfRelations_StartAction`, NULL = the started process's start has one action and it is
taken) - the start action a process whose start has several is started with; **`TemplateWorkflowSteps.SubProcessesDoneActionId`**
(→ the step's own action, `FK_TplWfSteps_DoneAction`, NULL = a person acts) - the step takes it by itself once its sub-processes
have all finished, credited to the one `Actors` row of type `SubProcesses` (`CK_Actors_Type`; its fixed Id comes with the migration).

Deliberately absent: a column pointing to the parent process (read from the step: `WorkflowSteps.WorkflowInstanceId`), a column pointing to the design
row (derived from the step's `TemplateWorkflowStepId` + the sub-process's `TemplateWorkflowId`), a new step type (`StepType`
didn't change).

**Engine (2026-10-12; `Engine/WorkflowEngine`):** when the process reaches a **Task** step that has sub-process rows (when the task row opens),
the engine starts a sub-process for each `TemplateWorkflowRelations` row of that step and writes the parent step into the sub-process's row. How many and
with which data: the parent process's code says (`[SubProcess("<relation-guid>")]`, SDK 1.15 — one sub-process per form, an empty list = none);
without code, one with an empty form. A sub-process opens on behalf of the person who took the action that led to that step (if the timer took the action, on behalf of the parent
process's initiator), with its own selected version, taking its start's only action; if it can't start, the parent process's action is rolled
back too (one transaction). No action can be taken on the parent step before the sub-processes finish (Completed or Cancelled). When the parent process is cancelled,
its running sub-processes (and theirs) are cancelled too. It is part of the design version (`VersionStep.SubProcesses`; if there are none, it isn't written to the JSON).
**Designer (2026-10-12):** **Sub-processes** in the Task step's panel — a process is picked and added, removed with × (asks first);
endpoints `POST api/Design/Steps/{id}/SubProcesses`, `DELETE api/Design/SubProcesses/{id}`. It goes into the audit log as "Sub-process".
The open decisions are in `README.md` To do 4.

### Work tracking (`Projects`, `ProjectTickets`, `Ticket…`)

User decision 2026-10-13, migration 0041–0043 (the schema, three stages) + 0044 (seed data). The first two phases of the screens are written
(project list, board, ticket page, backlog and sprint: `App.Application/Features/Projects`); the settings and the screens of the Stage 3 tables
don't exist yet. Only a standard ticket takes a sprint and points (a sub-ticket's are its parent's, not stored); in a closed sprint
the finished tickets stay, the unfinished ones leave; only a sprint that hasn't started can be deleted (the row is really deleted, its tickets go back to the backlog).
Work
tracking is part of the core product. Person, position, department, permission, "who" list, actor and file are **the existing tables**; the ticket
flow is **separate** from the process engine (so that a finished ticket can be reopened, a flow change shows on open tickets at once, a ticket can be edited
at any time, the number is per project).

**What is inside what:** a project has tickets — the project is the outer container, the ticket is inside; the link is on the ticket's row
(`ProjectTickets.ProjectId`). The names tell this order (like `TemplateWorkflows` → `TemplateWorkflowSteps`): everything that belongs to a project
starts with `Project…`, the shared definitions independent of a project with `Ticket…`. (`TicketProjects` was rejected because it reads as
"the ticket's projects".)

| Table | What it holds |
|---|---|
| `Projects` | Project: `Code` (the ERP in ERP-12; can't contain `-`; can change, 0054), `Name`, `LeadUserId`; `ProjectTemplates` migration (2026-11-06): `Description`, `ProjectCategoryId`, `Tone` (one of the product's tones, CHECK), `IsArchived` (read only, out of the lists; `IsDeleted` = in the trash) |
| `ProjectFeatures` (2026-11-06) | What a project turns on: PK (`ProjectId`, `Feature`), `Feature` = Backlog / Sprints / Estimation (CHECK); a row = on. With Sprints it works in Scrum, without in Kanban - derived, no column |
| `ProjectTemplates`, `ProjectTemplateTypes`, `ProjectTemplateFeatures` (2026-11-06) | What a new project starts from: `Name`, `Description`, `Family` (Software / Business), `TicketWorkflowId` (a company workflow its types get a copy of), `SortOrder`; its types and features. The product starts with Scrum, Kanban, Bug tracking, Task tracking, Project management (fixed GUIDs `5a7c3b20-…-3b01…05`); a project does not keep which template it came from |
| `ProjectCategories` (2026-11-06) | The company's groups of projects: `Name` (unique among the non-deleted), `Description` |
| `ProjectFormerCodes` (0054) | A project's former codes (PK `Code`): an old key or link still opens the ticket, no other project takes the code; written once, deleted when the project takes the code back |
| `ProjectTickets` | The project's tickets, the central table: `Number` (per project), type, priority (NULL = not given), **status** (`TicketStatusId`), `Title`, `Description` (rich text since 2026-11-06: a document `{"v":1,"blocks":[...]}` or, for plain paragraphs, the plain text as before - `RichText`), `ParentTicketId` (parent ticket), `DueDate`, `ReporterUserId` (who opened it), `OwnerUserId` (who has the ticket; Assignee on screen); 0042: `ProjectSprintId` (NULL = backlog), `BacklogRank`, `StoryPoints`; 0043: `EstimateMinutes`, `WatchAssignmentId` (watchers); `SearchText` (2026-11-06): its title and description as they are searched; `TicketDetails` (2026-11-06): `TicketResolutionId`, `StartDate`, `IsFlagged`, `RemainingMinutes` (NULL = the estimate less the time logged), `Environment` (rich text) |
| `TicketSetups`, `TicketSetupTypes`, `TicketSetupFields` (migration `TicketSetups`, 2026-11-06; until then `ProjectTicketTypes` + `ProjectTicketTypeFields`) | A setup: which types a project uses (`TicketSetupTypes`: PK (`TicketSetupId`, `TicketTypeId`) → `TicketWorkflowId`) and each type's custom fields (`TicketSetupFields`: `IsRequired`, `SortOrder`). `TicketSetups.ProjectId` NULL = a **company setup** (shared by every project whose `Projects.TicketSetupId` points to it - a shared-setup project; changed in Administration), set = **a project's own** (one at most, `UQ_TicketSetups_OwnProject`; that project's `TicketSetupId` is NULL - an independent project; changed by its administrators). The kind is not stored: `ProjectKinds.IsIndependent`; the one reader is `IProjectSetup` |
| `ProjectTicketComments` | Comments; the writer is `ActorId`; `Body` rich text like a description (2026-11-06); `SearchText` (2026-11-06) its words as they are searched |
| `ProjectTicketFiles` | Attachments: links a file in `Files` to a ticket; PK `FileId` (a file belongs to a single ticket) |
| `ProjectTicketChanges`, `ProjectTicketChangeItems` | History (below) |
| `ProjectSprints` (0042) | The project's sprints: `Name`, `Goal`, `EndDate` (planned end), `StartedAt`, `CompletedAt` |
| `ProjectBoardColumns` (0042) | The project's board columns (one board per project): `Name`, `SortOrder` |
| `ProjectBoardColumnStatuses` (0042) | Which status shows in which column; PK (`ProjectId`, `TicketStatusId`): a status is in a single column in a project |
| `ProjectTicketLinks` (0043) | A link between two tickets: `SourceTicketId`, `TargetTicketId`, type, the adding `ActorId` |
| `ProjectLabels`, `ProjectTicketLabels` (0043) | The project's label list and the ones attached to a ticket (ticket ↔ label many-to-many) |
| `ProjectTicketWorklogs` (0043) | Time spent on a ticket: `UserId` (who worked), `StartedAt`, `Minutes`, `Note` |
| `ProjectVersions`, `ProjectTicketVersions` (migration `TicketDetails`, 2026-11-06) | A project's versions (`StartDate`, `ReleaseDate`, `IsReleased`, `IsArchived`, `SortOrder`; name unique per project) and a ticket's: PK (`ProjectTicketId`, `ProjectVersionId`, `Kind` Fix / Affects). Late, progress and counts are derived |
| `ProjectFilters` (migration `BoardFilters`, 2026-11-06) | Saved filters of a project's ticket list: `UserId` (a person's own; NULL = the board's quick filter, made by who administers the project), `Name` (unique per owner in the project), `Query` (the list's filter, `TicketListQuery` as JSON - written and read only by `TicketFilter`), `IsShared` (everyone who may see the project lists it). Deleted for good (a view, nothing points at it). `ProjectBoardColumns.WipLimit` (same migration): the most cards a column should hold, 1-999, NULL = no limit - a warning only |
| `ProjectTicketFormerKeys` (migration `TicketFormerKeys`, 2026-11-06) | A key a ticket had before it moved to another project: PK (`ProjectId`, `Number`) → `ProjectTicketId`. The old key still opens the ticket (`ProjectAccess.FindTicket`) and the number is never given again in that project (TicketBook counts these with the tickets' numbers) |
| `ProjectComponents`, `ProjectTicketComponents` (`TicketDetails`) | A project's components (`LeadUserId`) and a ticket's (PK both ids) |
| `ProjectTicketVotes`, `ProjectTicketWebLinks`, `ProjectTicketCommentReactions` (`TicketDetails`) | A vote per person (PK ticket + person; the count is derived); links to web pages (`Url` http/https, `Title`, `ActorId`); a reaction per person per emoji on a comment (`Emoji` case-sensitive, as in the chat) |
| `ProjectTicketFieldValues` (0043) | A ticket's custom field values; PK (`ProjectTicketId`, `TicketFieldId`); the value is in one of the typed columns: `TextValue`, `NumberValue`, `DateValue`, `BoolValue`, `TicketFieldOptionId`, `UserId` |
| `TicketTypes` | Ticket types; `Kind` = Epic / Standard / SubTask (the parent rule); `ProjectId` (2026-11-06): NULL = the company's, set = a project's own (names unique per owner, as for `TicketStatuses` and `TicketFields`) |
| `TicketPriorities` | Priorities (`SortOrder`: the most important first) |
| `TicketResolutions` (`TicketDetails`) | How a done ticket ended (Done, Won't do, Duplicate, Cannot reproduce; `SortOrder`: the first is given when nobody chose). `ProjectTickets.TicketResolutionId` is set while the ticket is in a Done status and NULL otherwise (`TicketResolutionRule`); when it was resolved is derived from its history |
| `TicketStatuses` | Statuses; `Category` = ToDo (the start) / InProgress (in between) / Done (closing: resolved). `IsPassive` (`TicketStatusSettings`, 2026-12-10; `BIT`, 0 by default): no ticket moves into it any more and no workflow takes it anew - the tickets in it may leave; never a workflow's start. `NotifyAssignmentId` (same migration, NULL): who hears a ticket moved into it - its own `Assignments` list (people, positions, departments; a denied row wins), `FK_TicketStatuses_NotifyList` |
| `TicketWorkflows` | Flow: name + `InitialStatusId` (a new ticket's first status); `ProjectId` (0054): NULL = a template (Administration, a new project starts from a copy), filled = that project's own flow |
| `TicketWorkflowTransitions` | The flow's allowed moves: `FromStatusId` (NULL = from any status) → `ToStatusId`, `Name` (what the button says). A move without a row can't be made. `AssignmentId` (`TicketMoveWho`, 2026-12-10): who may take it - its own list (people, positions, departments; a denied one wins); NULL = whoever may move tickets in the project |
| `TicketWorkflowPlaces` (`TicketWorkflowPlaces`, 2026-12-10) | Where a status's box sits in its workflow's drawing (`X`, `Y`; one row per status the owner placed, unique per workflow and status). A status that leaves the workflow takes its row with it; a copy of a template gets its rows |
| `TicketLinkTypes` (0043) | Link types: `OutwardName` (blocks), `InwardName` (is blocked by) |
| `TicketFields`, `TicketFieldOptions` (0043) | Custom fields (`DataType` = Text / Number / Date / Bool / Option / User) and the options of an Option field |
| `Permissions.ProjectId` | The project scope of a permission rule (NULL = a general rule or a process rule) |
| `WorkflowInstances.ProjectTicketId` (0043) | If the process was started from a ticket, that ticket (NULL = not from a ticket) |

**Not stored (derived):** the key text (`Projects.Code` + `ProjectTickets.Number`); the ticket's flow ((`ProjectId`,
`TicketTypeId`) → `ProjectTicketTypes.TicketWorkflowId`); the flow's statuses (`InitialStatusId` + the ends of the transitions, no separate link
table); "is it done" (`TicketStatuses.Category`); the counts of comments, attachments, sub-tickets; an attachment's uploader and time (`Files`); a sprint's
state (`StartedAt` empty = future; filled and `CompletedAt` empty = active; both filled = closed); which sprints a ticket was in
(`ProjectTicketChangeItems`, `Field = ProjectSprintId`); time spent and remaining (the sum of `ProjectTicketWorklogs.Minutes`,
its difference from `EstimateMinutes`); the people watching a ticket (resolved from the `Assignees` rows); the statuses hidden on
the board (the project's flows' statuses with no `ProjectBoardColumnStatuses` row).

**Own flows and codes (0054, user decisions 2026-10-30):** a project edits **its own copy** of a flow: a new project copies the
chosen template (`TicketWorkflows.ProjectId IS NULL`) with its transitions, and its types point at the copy; the composite FK
`FK_ProjTicketTypes_Workflow` → `TicketWorkflows (Id, ProjectId)` lets a project use only its own flows (a template, or another
project's flow, can't be referenced). The migration copied every existing project's flows. A project's **code can change**: the
keys follow at once (they are derived), the old code goes to `ProjectFormerCodes`; a code is never in `Projects.Code` and
`ProjectFormerCodes` at the same time (code rule, under a lock), and a lookup by an old code finds the project.

**How to read the board (0042):** column = a `ProjectBoardColumns` row; a card's column is the column the ticket's status is tied to
(`ProjectBoardColumnStatuses`). Dragging a card to another column means changing its status to one of that column's statuses; if the flow has no such transition,
it can't be dropped. A ticket whose status isn't tied to any column doesn't show on the board. The backlog order is `BacklogRank`, moving into a sprint is `ProjectSprintId`.

**Watchers (0043):** no separate table; the ticket gets a "who" list (`ProjectTickets.WatchAssignmentId` → `Assignments`,
its rows `Assignees`: person, position, department), the same structure and the same resolver as the steps' watchers. The list belongs to a single ticket,
it is deleted when it becomes empty (column NULL = no one). `IX_Assignees_User` for "the ones I watch".

**How to read the history:** one save = one `ProjectTicketChanges` row (`Number` = which change of the ticket it is, `ActorId`,
`CreatedAt`). Only the **outgoing** value is kept: if the status changed, the status left is on that row, typed (`OldStatusId`), the previous value of the other
fields is in `ProjectTicketChangeItems` (`Field` = column name, `OldValue`). The new value isn't written: it is the old value of the next
change, or, if there is no next one, the current value on the ticket's row. Opening the ticket isn't a change
(`ProjectTickets.CreatedAt`, `ReporterUserId`). The current status is in one place: `ProjectTickets.TicketStatusId`.

**Rules the database protects:** `Projects.Code` is unique without a filter (a deleted project's code isn't given again); (`ProjectId`,
`Number`) and (`ProjectTicketId`, change `Number`) are unique, the numbers > 0; a ticket's type must be open in its project (composite FK
`FK_ProjTickets_ProjectType` → `ProjectTicketTypes`); a ticket can't be its own parent; definition names are unique among the non-deleted ones;
in a transition (flow, From, To) and (flow, From, `Name`) are unique, From ≠ To; in a permission rule the process and project scopes can't both be filled
(`CK_Permissions_OneScope`), uniqueness is `UQ_Permissions_CodeScope` (`Code`, `TemplateWorkflowId`, `ProjectId`; old name
`UQ_Permissions_CodeProcess`); 0054: a project's types use only that project's flows (composite FK), a flow name is unique among
the templates and within a project (`UQ_TicketWorkflows_ActiveName` on (`ProjectId`, `Name`)), a former code is unique (PK). 0042: a ticket and its sprint from the same project (composite FK `FK_ProjTickets_Sprint` → `ProjectSprints (Id,
ProjectId)`); a board column of the same project (composite FK `FK_ProjBoardColumnStatuses_Column`); at most one active sprint per project
(`UQ_ProjSprints_Active`); a closed sprint has started, a started one has its `EndDate` filled, `CompletedAt >= StartedAt`; the column name is unique
within the project. 0043: in a link (source, target, type) is unique and source ≠ target; a label name is unique among the project's non-deleted ones;
`Minutes > 0`; in a custom field value **exactly one** of the six value columns is filled (`CK_ProjTicketFieldValues_OneValue`) and the option is an option of that
field (composite FK `FK_ProjTicketFieldValues_Option` → `TicketFieldOptions (TicketFieldId, Id)`); a type's custom field
only if the type is open in that project (composite FK → `ProjectTicketTypes`).

**Three dependencies kept on purpose:** in the `ProjectTickets` (sprint → project), `ProjectBoardColumnStatuses` (column → project) and
`ProjectTicketFieldValues` (option → field) tables a column can also be found from another column; the column is needed, so it
stays, and the composite FKs above block writing an inconsistent value (3NF; the other 21 tables are BCNF).

**Rules the code will protect (when the backend is written, in the single writing class):** a ticket's status must be defined in its flow and the move must be
allowed in the flow; a status can't leave a flow while the project has tickets in it, nor a type leave a project while it has tickets (user
decision 2026-10-30: blocked with the count, no mapping); a new code is in neither `Projects.Code` nor `ProjectFormerCodes` (but the project's own
former code); the parent ticket rule follows `Kind` (a SubTask's
parent is a Standard, a Standard's parent an Epic); the number is `MAX + 1`, under a project lock; an empty change row isn't written; for the same target, a transition
"from any status" and one from a single status aren't both defined; the category of a used status doesn't change; a label must be from the ticket's own project;
the watcher list has only person, position and department rows; the filled value column of a custom field must match the field's `DataType` and
the `DataType` of a used field doesn't change.

**Permissions:** the existing rule structure, with a project scope (the general rule is the default for all projects; if the project has its own rule, that one).
The codes are `project.browse` (sees the project and its tickets), `project.work` (opens, edits, moves tickets, writes comments), `project.admin`
(types, flow, board, sprint). Each code covers the previous ones (`admin` ⊃ `work` ⊃ `browse`), the project's lead (`LeadUserId`)
manages their own project without a row, the general `project.admin` rule also allows opening new projects — the rule's single place is
`Features/Projects/ProjectAccess`. The general rule for the three codes came with 0044 (their lists are empty) and lives in `PermissionCodes` /
`PermissionCatalog`. A "general rule" is now a rule with neither a process **nor** a project (`Grants.IsGeneral`; the resolver,
the Permissions service and the startup check use the same definition).

**Seed data (0044; data only):** if the tables are empty — types Epic (Epic), Story / Task / Bug
(Standard), Sub-task (SubTask); priorities Highest … Lowest; statuses To Do (ToDo), In Progress and In Review (InProgress),
Done (Done); the flow "Software workflow" (start To Do; a transition to every status **from any status**, so a card can be dragged to any
column); link types blocks, relates to, duplicates, clones. The admin can change all of them later (the settings
screen in the next phase). A new project's board is built from the statuses of the chosen flow: one column per status
(`BoardLayout.ColumnsFor`).

**0054:** `TicketWorkflows.ProjectId`, `ProjectFormerCodes`, `AssigneeType` `DepartmentTree` (the settings screens).
**Stages (all three applied; 24 tables + two columns on shared tables):** 0041 the ticket record and its flow (12 tables +
`Permissions.ProjectId`); 0042 board and sprint (3 tables + 3 columns on `ProjectTickets`); 0043 link, label, time, custom field
(9 tables), estimate and watchers on `ProjectTickets`, `WorkflowInstances.ProjectTicketId`, `IX_Assignees_User`; 0044
seed data and permission codes (the schema doesn't change).

**Searching tickets by words (2026-11-06, migration `TicketSearch`, the work tracking plan's P0):** `ProjectTickets.SearchText` (title +
description) and `ProjectTicketComments.SearchText` (body) - the texts as people read them (a mention as the person's name), normalized
like every searched text (`SearchText.Normalize`); the one writer is `TicketSearchText` (TicketBook with the title and the description,
the comment writer with the body). A full-text index on each (SQL Server `CONTAINSTABLE`, PostgreSQL `"SearchWords"` + GIN), made at start
(`EnsureSearch`); the search is `ITicketSearch` (one class per database) and finds tickets of the projects the caller may browse.

**Deliberately absent:** version (release), resolution, component, vote, security level, a separate "creator" field; notifications, saved filters,
dashboards and automation are separate topics outside the database. **Next (with a separate approval):** the backend (entities, services, endpoints, permission codes)
and the screens.

### Ticket notifications (`ProjectTicketMentions`, `NotificationReads`)

User decision 2026-10-27, migration 0049. The person **assigned** to a ticket (if someone else assigned them), **mentioned** in a ticket (`@` in the description or a comment) and
the one whose ticket **gets a comment** (the reporter, the assignee, those who commented before; if the comment mentions them, it counts as a mention) get a notification: live
(browser) and the notifications panel on screen (no separate page). The person who did it and those who can't see the project don't get one.

- **The notification itself isn't stored:** an assignment is derived from the ticket's history (the last change of `OwnerUserId`; otherwise the ticket's opening), a comment
  from `ProjectTicketComments`, a mention from the table below. If the assignment moves to someone else or the comment is deleted, the notification goes too.
- **`ProjectTicketMentions`:** built from the `<@Id>`s in the text (`MessageText`, chat's rule); a row isn't updated, it is added or
  deleted. `ProjectTicketCommentId` filled = in a comment, NULL = in the description; for one in the description `ProjectTicketChangeId` is the record that changed the
  description (who, when); both NULL = when the ticket was opened (`ProjectTickets.CreatedAt`, `ReporterUserId`);
  `CK_ProjTicketMentions_Place` prevents both being filled. The row of a person mentioned again (and the moment they were first mentioned) stays.
  The single writing place is `Features/Projects/TicketMentions` (`TicketBook` calls it for the description, `TicketService` for comments).
- **`NotificationReads`:** one row per person, the moment they last opened the panel (`ReadAt`); later ones are unread, opening the panel
  reads all of them (no reading one by one). No `UpdatedAt`: the row's only changing value is `ReadAt` (a deliberate exception with the user's approval).
  All notifications of someone with no row at all count as unread. The read moment wasn't put on `Users`: `Users` is audited, every opening
  would go into the audit log.

The rules are in one place: who gets told when and how the inbox is derived, `App.Application/Features/Notifications/TicketNotices`;
the screen and the badge `NotificationService` (`GET api/Notifications?before`, `GET Badge`, `PUT Read`).

```sql
-- Where a person was mentioned (newest first): in a comment or in the description
SELECT t.Number, m.ProjectTicketCommentId, COALESCE(c.CreatedAt, ch.CreatedAt, t.CreatedAt) AS At
FROM dbo.ProjectTicketMentions m
JOIN dbo.ProjectTickets t ON t.Id = m.ProjectTicketId
LEFT JOIN dbo.ProjectTicketComments c ON c.Id = m.ProjectTicketCommentId
LEFT JOIN dbo.ProjectTicketChanges ch ON ch.Id = m.ProjectTicketChangeId
WHERE m.UserId = @UserId
ORDER BY At DESC;
```

### Sign-in (`Users` sign-in columns, `SignInEvents`)

User decision 2026-10-27, migration 0050. A person signs in with their work e-mail and password; the code is the product's own (no package,
ASP.NET Core Identity's approach was taken as the model). `Users.Username` was removed: the sign-in name is `Email` (unique; case
doesn't matter in the lookup). What came to `Users`:

- **`PasswordHash`** (can be `NULL`; NULL = no password, the person sets it with the invitation link): `v1$k1$<iterations>$<salt>$<hash>` —
  a **pepper** with HMAC-SHA256 on top of PBKDF2-HMAC-SHA512 (`Auth:PasswordIterations`, default 210,000): the key isn't in the database
  but in `App_Data/auth.key` (generated at first startup, while nobody has a password; only the API's account reads it) or `Auth__Pepper`.
  If the key file is missing while passwords exist, it is **not regenerated** (all passwords would silently break): at startup it writes an error, nobody
  can sign in, the file is put back from a backup. Its backup is kept apart from the database backup. If the iterations or the key change, the old hash is
  redone when the person signs in.
- **`SecurityStamp`**: random; when it changes, all of the person's sessions and links end (password changed / set,
  "Sign out everywhere", two-step sign-in turned on / off, the person deleted). The access token checks it on every request.
- **`AuthenticatorKey`** (NULL = two-step sign-in off): the TOTP key, encrypted with AES-GCM using a key derived from the pepper key.
  **`RecoveryCodes`**: the hashes of the 10 unused recovery codes (separated by `;`); a used one drops out.

Sessions aren't stored: the access token (`Auth:AccessMinutes`, 15) and the refresh token (an HttpOnly cookie in the browser — session `Auth:SessionHours`,
"Keep me signed in" `Auth:RememberDays`; in the response for an app, `Auth:RefreshDays`) are sealed with the server's Data Protection keys
(`App_Data/keys`) and contain the person and their stamp. That is why there is no per-device session list and no closing a single session
(on purpose). The invitation / reset link (`password.html?token=`, `Auth:LinkHours`) is tied to the stamp too: it dies once the password is set.

**`SignInEvents`:** every sign-in, sign-out, rejected attempt, lockout and password / two-step sign-in change is a row (`Kind`;
`Reason` on `Failed`). If the person is known `UserId`, otherwise the typed `Email` (not both, `CK_SignInEvents_Who`).
It can't be changed (`TR_SignInEvents_NoUpdate`). `CreatedAt` keeps milliseconds: the events are ordered by it. **The lockout isn't stored, it is derived from here** (single place `Features/Auth/Lockout`): after the last
"clearing" event (`SignedIn`, `Unlocked`, `PasswordSet`, `PasswordReset`, `PasswordChanged`), `Auth:LockoutAttempts`
(4) wrong passwords or two-step codes → `LockedOut` (`Auth:LockoutMinutes`, 15); every lockout is the same, however many
came before; an admin may end it sooner (`Unlocked`). `Stopped` (until an admin unlocked) is no longer written since 2026-12-23: its old rows stay and count as a `LockedOut`. An attempt while locked is written as `Failed` / `TooMany` but isn't counted. Retention
`Auth:SignInRetentionDays` (without it nothing is deleted; `TimerRunner` once an hour): old events go, but the last events that determine a person's lockout
stay. There is also an attempt limit in memory (`Auth:SignInAttemptsPerMinute` per address + e-mail, `Auth:AddressAttemptsPerMinute`
per address).

The single writing place is `App.Persistence/Auth/SignInStore` (`ISignInStore`); the rules are in `Features/Auth` (`AuthService` for the person themselves,
`SignInAdminService` for the admin, startup and retention). On a first installation the first admin sets their password on the setup page; on an installation whose admins have
no password yet (made before passwords) the API writes their links to the log and to `App_Data/first-sign-in.txt` (the file is deleted once someone
has a password); the admin gives the others their links from the Organization screen. The sample data (`sample-*.sql`) also creates people without passwords: since the password hash depends on the installation's key, a ready-made
hash can't be written into the SQL.

```sql
-- A person's latest sign-in events (newest first)
SELECT TOP 50 e.CreatedAt, e.Kind, e.Reason, e.IpAddress, e.UserAgent
FROM dbo.SignInEvents e
WHERE e.UserId = @UserId
ORDER BY e.CreatedAt DESC;

-- Attempts with unknown e-mails (per address, the last day)
SELECT e.IpAddress, COUNT(*) AS Attempts, MIN(e.CreatedAt) AS FirstAt, MAX(e.CreatedAt) AS LastAt
FROM dbo.SignInEvents e
WHERE e.UserId IS NULL AND e.CreatedAt > DATEADD(DAY, -1, SYSUTCDATETIME())
GROUP BY e.IpAddress
ORDER BY Attempts DESC;
```

### Chat (`Channels`, `ChannelMembers`, `ChannelMessages`, `ChannelMessageVersions`, `ChannelMessageReactions`, `ChannelMessageFiles`, `ChannelMessageMentions`)

User decision (2026-10-15; migration 0045 plan Phase 1, 0046 Phase 2, 0047 Phase 3; meetings 0048 below). Part of the core product, its tables are in `dbo`;
the name tells ownership (`Channels` → `ChannelMessages` → `ChannelMessageVersions`).

- **Channel** (`Channels.Kind`, CHECK): `Public` (everyone sees it; whoever joins adds it to their sidebar), `Private` (only those on its list —
  `AssignmentId` → the shared "who" list: person / position / department, "–" excluded), `Direct` (a direct message: its people are in
  `ChannelMembers`, written when it is opened, they don't change; it has no name — `CK_Channels_Name`), `Assistant` (migration 0055: one person's
  conversation with the assistant, its one member the person, one per person — `ChannelBook.OpenAssistantAsync` under its lock; no name; the answers' `ActorId` is the assistant's actor). `CK_Channels_Assignment`: a list only
  on `Private`. The name is unique among the channels that have a name (`UQ_Channels_Name`, archived ones included). `ArchivedAt` filled = archived:
  visible, can't be written to, leaves the sidebar. Who opened the channel isn't stored: the channel's members manage it.
- **A person's state in a channel** (`ChannelMembers`, `(ChannelId, UserId)` unique): `LastReadNumber` = the highest message
  number they have read; the unread count is derived from it (others' non-deleted messages with a higher number). `MutedAt` (0047) filled =
  the person muted the conversation: it doesn't show bold, no notifications come, it doesn't go into the menu badge (except a message that mentions the person). In Public
  the row's existence means "joined" (deleted on leaving, opened with the last number of that moment on joining); in Private the row opens on the first read
  or when muted (access comes from the list); in Direct the rows are the channel's people.
- **Retention period** (`Chat:RetentionDays`, without the setting nothing is deleted): a thread is deleted as a whole — the root message and all its replies
  once past the period, with their reactions, mentions, old texts and attachment links; an attachment's `Files` row is deleted too, if another table
  (work tracking, a process table) points to it the foreign key refuses and it stays; if no other file has the same SHA-256 content, it
  also goes from the file store. A number doesn't come back: the next number continues from the larger of the largest remaining message number and the largest read
  mark (no column needed).
- **Online information** isn't written to a table: a person with an open live connection is online (the server's memory).
- **Status (migration 0051, user decision 2026-10-28):** the person's own choice `Users.Availability` (`Busy`, `Away`; NULL =
  Available; `CK_Users_Availability`), from the menu at the top right. The status others see isn't stored, it is calculated
  (`Features/Realtime/PresenceStatus`): no connection = Offline; otherwise their choice, and without a choice Away if inactive for `Chat:AwayMinutes` (10)
  minutes, Available otherwise. The column is written directly (`ExecuteUpdate`): it doesn't go into the audit log and doesn't change
  `UpdatedAt`. Busy is only shown; notifications continue.
- **Message** (`ChannelMessages`): `Number` is the order within the channel — the application gives it, under the channel's lock (`IAppLocks`, the largest + 1);
  `(ChannelId, Number)` unique, paging and unread follow this order. The writer is `ActorId` (Actors; a person's actor is their own Id). Deletion
  is soft (`IsDeleted`): the text stays on the row, the screen doesn't show it. The writer edits and deletes; a manager can't access conversations.
- **Old text** (`ChannelMessageVersions`): every edit is a row — the text before the change and the moment. The editor is always
  the writer (not stored); "(edited)" = a version row exists. The rows are written once.
- **Reply thread** (0046): `ChannelMessages.ParentMessageId` → the message that is the thread's root (`FK_ChanMessages_Parent`, NULL = the channel's
  main stream); one level — a reply to a reply is written to the same root. A reply also takes a number from the channel's order; the unread and @ counts count only the main
  stream, a reply doesn't move the read mark. `IX_ChanMessages_Parent` (filtered) for a thread's replies and their count.
- **Pinning** (0046): `ChannelMessages.PinnedAt` filled = pinned (who pinned it isn't stored); a deleted message's pin goes away.
- **Search text** (0046): `ChannelMessages.SearchText` = the text, mentions with the person's name, normalized with the same rule as process search
  (`SearchText.Normalize`); written together with the message, refreshed when edited. The full-text index sits on it,
  created if the full-text component is installed (otherwise the migration skips it and warns; once the component is installed, 0046 is run again). Messages written before 0046
  have an empty search text (they aren't searched).
- **Reaction** (`ChannelMessageReactions`, 0046): one row per person per emoji (`UQ_ChanMsgReactions_Emoji`); when taken back, the row
  is deleted. `Emoji` is `NVARCHAR(32) COLLATE Latin1_General_BIN2`: under the database's default collation (`SQL_Latin1_General_CP1_CI_AS`)
  different emojis can count as equal (`N'👍' = N'🎉'` comes out true), the binary comparison tells them apart.
- **Attachment** (`ChannelMessageFiles`, 0046): the `ProjectTicketFiles` shape — key `FileId` (a file belongs to a single message), who uploaded it and
  when is on the file itself (`Files`). Only the writer's own upload that isn't linked yet can go into a message.
- **Mention** (`ChannelMessageMentions`, 0046): the people a message mentions, key `(ChannelMessageId, UserId)`; derived from the
  `<@person-Id>`s in the text, built when writing and editing (on an edit only the difference is written). Stored so that "messages that mention me" and
  the channel's @ count can be found without scanning the text (`IX_ChanMsgMentions_User`).
- **Not stored:** the unread and @ counts, the channel's last message and its time, "(edited)", the editor, who opened the channel, the reply count and the last
  reply's time, who pinned.
- **Audit log:** messages and direct messages don't go in; since a Private channel's list is in `Assignments`, a change to its list
  goes into the log.

The rules are in one place: who sees / writes / manages and to whom the news goes, `App.Application/Features/Chat/ChannelAccess`; the single writing
gate `ChannelBook`; mention, search text and emoji `MessageText`; search `IMessageSearch`; retention `IChatRetention`.

### Meetings (`Meetings`, `MeetingParticipants`)

User decision (2026-10-15; migration 0048, plan Phase 4). A meeting starts from a channel or a direct message and
leaves a **card** (a message) there.

- **`Meetings`:** `ChannelMessageId` → the card (`UQ_Meetings_Message`: a card has a single meeting). The meeting's channel, starter
  and start time are read from the card, not written here again. The `Id` is also the name of the room on the media server (LiveKit).
  `EndedAt` filled = ended: after the last person left, nobody came in for `Meetings:EmptyMinutes` (default 5); its value is the moment the last
  person left (if nobody came in, the moment it started). An ended meeting can't be joined; a new one is started.
- **`MeetingParticipants`:** every join is a row — who (`ActorId`; a person's actor is their own Id), when they came in (`JoinedAt`),
  when they left (`LeftAt`, NULL = inside; `CK_MeetingParts_Left`: leaving can't be before joining). The API writes the rows: the browser's
  media connection goes through the API; when the first connection opens it is "joined", when the last connection closes and stays closed for a few seconds it is
  "left" (a browser that reconnects after a network change doesn't open a new row). When the media server restarts, the open rows are closed.
  After the meeting ends, who attended is only in these rows.
- **Not stored:** who is inside (from the rows with an empty `LeftAt`), the number of participants and the duration (from the rows and the card), the media
  server's key (`App_Data/meetings.key`, the installation's own file), online information. Since 2026-10-27 (user
  decision, the schema didn't change): the **host** is derived (the starter = the card's writer, and those who can manage the channel); the **lock and the door** (those knocking
  while it is locked, those let in, those turned away) are in the API's memory (`MeetingDoor`) — a meeting doesn't live longer than the media server,
  when it restarts the meetings close anyway; a **raised hand** is the person's attribute on the media server, a **reaction** is on the data
  channel, neither is saved. The **attendance report** is calculated from these rows (per person the first join, the last leave, the total duration,
  how many times), for the host only; CSV with the reports' exporter. The **meeting chat** is the card's reply thread (`ChannelMessages`):
  someone in the meeting right now reads and writes that thread even if they can't see the channel (the single exception to the channel access rule; they can't pin).
- When chat's retention period deletes a thread, it also deletes its card's meeting and the join rows.

The rules are in one place: who joins ("every employee who gets the link", if the meeting is going on and the media server is running) and the card's
news, `App.Application/Features/Meetings/MeetingService`; the single writing gate `MeetingBook` (the card through the channel's gate `ChannelBook`,
in the same transaction).

### The assistant's computers (`AssistantMachines`)

User decisions 2026-11-07, migration `AssistantMachines`. The assistant's model runs on a Windows PC of the customer's (the Arvord AI app,
`AssistantPC/`), which connects out to the server. A row per computer:

- **`Id`** comes from the pairing code an administrator made (sealed by the server's keys, nothing stored for it): the row takes it, so a code
  works once. **`Name`** — the computer's name as Windows calls it (`NVARCHAR(100)`); a computer paired again takes the place of its
  earlier row of that name (unless that one is connected). **`KeyHash`** — the SHA-256 of its key in hex
  (`NVARCHAR(64)`; the key itself is given to the app once and kept there, sealed by Windows; never in the audit log). **`Model`** — the Ollama
  model an administrator chose (`NVARCHAR(200)`, NULL = none yet). **`IsOn`** — the administrator's switch (default 1); the assistant is on while a
  computer is switched on (no setting for it). `CreatedAt`, `UpdatedAt`.
- **Not stored:** whether it is connected and when it was last seen, its memory, graphics cards and free disk, the models on its disk, a
  download's progress, how fast it answers - the app tells them on its connection and the server keeps them in memory (`AssistantLink`); after a
  restart the computer connects again within seconds.
- The administrators' changes are in the audit log (area **Assistant**); the computer's own pairing and leaving are not (no person makes them).
  The one writer is `App.Application/Features/Assistant/AssistantMachineService`.

### Company settings (`CompanySettings`)

2026-12-06, migration `CompanySettings`. One row, `CompanySetting.CompanyId`, never deleted, made at start when missing
(`CompanySettingsSetup.Ensure`, in English): **`Language`** (`NVARCHAR(10)`, `'en'` by default, `CK_CompanySettings_Language`: one
of `Languages.All` - `'en'`, `'tr'`; a new language changes the check), the language every screen shows (Administration → Company
settings). `UpdatedAt`. Migration `CodeHost` (2026-12-10): **`CodeHostKind`** (`NVARCHAR(20)` NULL, `CK_CompanySettings_CodeHostKind`:
`'GitHub'`, `'GitLab'`, `'AzureDevOps'`; NULL = none) and **`CodeHostSecret`** (`NVARCHAR(1000)` NULL): the secret the host signs its
hooks with, sealed with the server's Data Protection keys (`App_Data/keys`) - a copy of the database alone does not give it; not in
the audit log, not in the SDK row.

```sql
SELECT "Language", "CodeHostKind", "UpdatedAt" FROM "CompanySettings";
```

### The code host's development (`CodeItems`, `ProjectTicketCodeItems`)

2026-12-10, migration `CodeHost` (README "To do" 6 G; the rules: `BackEnd/CLAUDE.md` "The code host"). Written only by the hook
(`CodeHostService`), runtime data, not audited.

- **`CodeItems`** - a commit, branch or pull / merge request: `Kind` (`'Commit'`, `'Branch'`, `'Request'`), `Repository`, `Ref` (a
  commit's id, a branch's name, a request's number; `UQ_CodeItems_Ref` over the three), `Title` (a commit's first line, a request's
  title; NULL for a branch), `Url` (on the host), `Author`, `State` (a request's `'Open'`, `'Merged'`, `'Closed'`), `SourceBranch` /
  `TargetBranch` (a request's), `At` (made on the host; a branch: first told of), `CreatedAt`, `UpdatedAt` (a request's change). Only
  what names a ticket is written; a branch deleted on the host is deleted with its links.
- **`ProjectTicketCodeItems`** - the tickets each names by key (`ProjectTicketId` + `CodeItemId`, the key; `CreatedAt`); only added.

```sql
-- A ticket's development (the ticket's Id), the newest first.
SELECT i."Kind", i."Repository", i."Ref", i."Title", i."State", i."At", i."Url"
FROM "ProjectTicketCodeItems" l JOIN "CodeItems" i ON i."Id" = l."CodeItemId"
WHERE l."ProjectTicketId" = '00000000-0000-0000-0000-000000000000'
ORDER BY i."At" DESC;
```

### Business calendar (`BusinessCalendars`, `BusinessCalendarHours`, `BusinessCalendarHolidays`)

User decisions 2026-11-15, migration `BusinessCalendar`. The company has **one** calendar, and every count of working time comes
from it (the rules: `BackEnd/CLAUDE.md` "Business calendar", in one place `App.Application/Features/Calendar/WorkingTime`).

- **`BusinessCalendars`** - one row, `BusinessCalendar.CompanyId`, never deleted: **`TimeZone`** (`NVARCHAR(64)`, an IANA id such as
  `Europe/Istanbul`) - the wall clock the week and the holidays are read in, never the server's. `UpdatedAt`. The API makes the row at
  start when it is missing (`CompanyCalendar.Ensure`): the server's time zone and Monday-Friday 09:00-18:00.
- **`BusinessCalendarHours`** - the working week's ranges: **`Weekday`** (`'Monday'` … `'Sunday'`, `CK_BizCalHours_Weekday`),
  **`StartTime`**, **`EndTime`** (`TIME(0)`; `CK_BizCalHours_Range`: start before end, or an end of `00:00` = midnight). A day can have
  several ranges (a lunch break is the gap between two); a day without one is not a working day - there is no "is working" column. The
  week is saved whole and its rows replaced, so a row has `CreatedAt` and no `UpdatedAt`.
- **`BusinessCalendarHolidays`** - **`Name`** (`NVARCHAR(100)`), **`FirstDay`**, **`LastDay`** (`DATE`; `CK_BizCalHolidays_Days`),
  **`OffFrom`** (`TIME(0) NULL`: the first day is off only from then - an eve; NULL = the whole day), **`EveryYear`** (default 0: the
  same dates every year from its own year on). `CreatedAt`, `UpdatedAt`. A holiday is deleted for good.
- No keys between them: there is one calendar. What reads it: a timer that counts working time (`TemplateWorkflowSteps.TimerCounts`) and
  the scheduled starts (their clock, and `TemplateWorkflowSchedules.OnNonWorkingDay`).

```sql
-- The working week and this year's holidays
SELECT Weekday, StartTime, EndTime FROM BusinessCalendarHours ORDER BY Weekday, StartTime;
SELECT Name, FirstDay, LastDay, OffFrom, EveryYear FROM BusinessCalendarHolidays ORDER BY FirstDay;
```

### Inventory and trade package (optional, `process` schema)

It isn't part of the product's schema (the EF model): the tables are created at API startup from the `App.Processes/Inventory`
data module (`[DataModule]`), the constraints are added by the module's migrations — on SQL Server `0001` to `0029`
(`*.sqlserver.sql`, grown step by step), on PostgreSQL their end state in one file, `0001_rules.postgresql.sql` (the same
checks, keys, indexes and rows by the same names; recorded as `0001_rules.sql`); the process designs are installed and
brought up to date by `db/package-inventory.sql` (it may run again; "Setup order" above). The module's tables have no prefix (2026-10-11, module migration `0004_tables.sql`): `Item`, `ItemRecipe` +
`ItemRecipeLine` (recipes: Item ↔ Item many-to-many, through a recipe; below, "Recipes"; `ItemComponent` until 2026-10-23),
`ProductionItemPart` (the list sent to production), `ItemAlternate` (alternates, below, "Alternates"), `Stock`, `Purchase` + `PurchaseLine`, `Sale` + `SaleLine`, `Production` + `ProductionItem`
(production ↔ item many-to-many) + `ProductionRelation` (production ↔ production many-to-many: `ParentProductionId`, `ChildProductionId`; a
production can have several child and parent productions, it can't be under itself; module migration `0008_production_relation.sql`), `Company`, `SupplierItem`, `ItemFile` (`ItemImage` until 2026-10-26), `SupplierPrice`, `SupplierPriceNote` (`PurchaseQuote`, `PurchaseQuoteNote` until 2026-10-26), `Warehouse` (warehouses; below, "Warehouses"), `UnitOfMeasure` (units of measure; below, "Units"), `Brand`, `ItemLot`,
`ItemLotDelivery` (brand, lot and serial; below, "Brand, model, lot and serial"), `Repair`, `RepairFault`, `RepairPart`,
`RepairReason` (repair; below, "Repair"), `ProductionLog` (production log; below, "Production log and performance"), the card's
master data (below, "Stock card master data"), `Address`, `StockTransfer`, `StockTransferLine` (below, "Addresses and transfers
between warehouses"), `PurchaseReceipt`, `SaleDelivery` (below, "Receipt and delivery rows").
`process.Stock` (one row per item **per warehouse**; below, "Warehouses") stores only `Ready` (free, not negative).
`Embedded` (inside the products that are here) has **not been stored** since 2026-10-26 (module migration `0024_receipts_and_stock.sql`, user
decision): when read, it is calculated from the default recipes and what is here (`StockBook.NumbersOf` / `Totals`: what each parent item has
here — Ready + reserved + its own Embedded — × the quantity in one of it); when a recipe changes, it shows correctly at once. `Reserved`
(parts reserved for production) has **not been stored** since 2026-10-23 (module migration `0016_recipes.sql`): it is the total of the sent lists of
open (Running) productions, in the default warehouse (`StockBook.ReservedOf`; until 2026-11-24 a production an administrator
cancelled stayed in it, its parts never given back - since then its `[Cancelled]` code gives them back); the screens still show it by the column's name. Earlier migrations
`0002_reserved.sql`, `0003_reserved_parts.sql` had removed the old `Producing` and `OnLine`. Quantities were whole numbers from 2026-10-11 to 2026-10-23 (module migration `0009_whole_quantities.sql`, `INT`); today they are in the item's unit and decimal (below, "Units", `0017_units_and_decimals.sql`). The total isn't stored (Ready + Embedded + Reserved; the `Total` column
was removed in 0005). The screens show each number by its column's name (Ready, Embedded, Reserved, Total). There is no movement table (`StockMovement` was removed in module migration 0006): who did what, when, is in the process's own record; the received,
delivered and made quantities aren't stored either (`Received`/`Delivered`/`Made` were removed in module migration 0007). `ProductionItem.Ready` (made) and `InProcess` (being made) had been added on 2026-10-11 (module migration `0010_production_item_progress.sql`), were never written, and were removed on 2026-10-26 (`0021_production_logs.sql`): the production logs tell both (below, "Production log and performance"). **There is no acquisition type column** (user decision 2026-10-11; `Item.AcquisitionType` and a separate type table were discussed, not added): whether a product is produced or bought is derived — one with lines in its default recipe is produced, one without is bought. Production is done in one go
(Done) or cancelled (Cancel); what it reserves is the sent list (below, "Recipes"). Only the `StockBook` class writes `Ready`; since no stored derived number is left, no drift check is needed either (the old `db/dev/inventory-check.sql` has no function). The Id of a purchase, a sale and a production
is the Id of its own request (no column is added to `WorkflowInstances`; number, date, status come from there with a join).

**Warehouses (user decision 2026-10-12, module migration `0013_warehouses.sql`).** `Warehouse`: `Name` (unique among the non-deleted
ones, `UQ_Warehouse_ActiveName`; no code column — a warehouse is picked by its name), `IsDefault` (exactly one, `UQ_Warehouse_Default`),
`WarehouseTypeId` → `WarehouseType` (NOT NULL), `IsDeleted`, `CreatedAt`, `UpdatedAt`. If there is no default warehouse, the migration opens `Main`
(on a new installation too). **Warehouse types (user decision 2026-10-23, module migration `0015_warehouse_types.sql`):** what a warehouse
is (main, production, finished goods…) is in a separate table: `WarehouseType` (`Name` unique among the non-deleted ones, `UQ_WarehouseType_ActiveName`;
`IsDeleted`, `CreatedAt`, `UpdatedAt`); every warehouse is tied to a type, a type can have several warehouses. The default warehouse's type is
`Main` (opened by `0013` on a new installation, by `0015` on an existing database; warehouses without a type are tied to it). Behaviour by type (e.g. production
takes the part from the production warehouse) doesn't exist yet; today the type only says what the warehouse is. The counts are one row **per item per
warehouse**: `Stock` carries its own `Id`, `ItemId` → `Item`, `WarehouseId` → `Warehouse`, the two together unique
(`UQ_Stock_ItemId_WarehouseId`). Earlier it was a single row per item and `Id` was the item's Id (`FK_Stock_Item`; removed): the existing
rows were tied to their items and the default warehouse, no number changed. `Item` and the `ItemComponent` of that day didn't change — the product
structure is independent of the warehouse.

Using warehouses is optional: every operation that doesn't pick a warehouse works in the default warehouse (`new StockBook(context)`; another warehouse is
`new StockBook(context, warehouseId)`), so with a single warehouse the package works as before. `Embedded` is calculated per warehouse too (a
part inside a product is in the warehouse where the product is). An item's total is the total of its warehouses
and isn't stored (`StockBook.Totals`; Stock report and the product tree show it). An item's row in a warehouse opens when it first
enters there; in a warehouse without a row its counts are zero. The old `Warehouse` removed in 0005 was something else (the place of a stock
movement, a single row `Main`). **Documents have no warehouse column** (user decision 2026-10-26): there is a single warehouse table; purchase, sale and
production work in the default warehouse, moving between warehouses is done with a transfer (below). The Warehouses page (2026-11-25) adds,
changes and removes warehouses (a warehouse that holds stock, or the default one, cannot be removed: `RemoveFromUse.WarehouseProblem`) and
starts their counts. Not there: rules by type (on purpose), a type screen, a warehouse choice on the documents.

**Alternates (user decision 2026-10-16, module migration `0014_item_alternates.sql`).** `ItemAlternate`: the card's many-to-many
relation to itself. `ItemId` → `Item`, `AlternateItemId` → `Item`: Alternate can be used in place of Item. `IsTwoWay` (on by
default): each can be used in place of the other; if off, only Alternate replaces Item, not the other way round. The pair is unique
(`UQ_ItemAlternate_ItemId_AlternateItemId`), a card can't be its own alternate (`CK_ItemAlternate_NotItself`). A pair is a single row:
while (A, B) exists, (B, A) isn't added — the code that writes it protects this, a CHECK can't see another row. Being an alternate doesn't spread by itself: the A–B and B–C
rows don't bring A–C, that is its own row. A card isn't deleted, it is taken out of use (`IsDeleted`); its rows stay, the alternate
lists skip it. An alternate isn't tied to a recipe (`ItemRecipeLine`): the part designed in the recipe stays, its alternates are read from the card;
when sending to production, the chosen alternate is written to the sent list (below). There is `UpdatedAt` (`IsTwoWay` can change), no `CreatedAt`
(like a recipe line). The Item card writes it (its Alternates table: "either way" or "only in place of this one"); `StockBook.AlternatesOf`
reads it for Produce's "Alternates chosen".

**Recipes (user decision 2026-10-23, module migration `0016_recipes.sql`).** How an item is made is in its own table:
`ItemRecipe` (`ItemId` → `Item`, `Name`, `IsDefault`, `IsDeleted`, `CreatedAt`, `UpdatedAt`; the name is unique among the item's non-deleted recipes
`UQ_ItemRecipe_ActiveName`, exactly one default per item `UQ_ItemRecipe_Default`). An item can have several recipes
(e.g. automatic line, made by hand). The lines are `ItemRecipeLine` (`ItemRecipeId` → `ItemRecipe`, `ComponentItemId` → `Item`,
`Quantity` > 0; the two together unique): the old `ItemComponent`, renamed with the same model GUID; `ParentItemId` was removed
(the item is read from the recipe). A subassembly's parts open from its default recipe; no item can get inside itself
through any of its recipes (`StockBook`; not a CHECK because it spans two tables). A recipe changes freely. **The list sent to production** is
`ProductionItemPart` (`ProductionItemId` → `ProductionItem`, `ItemId` → `Item` — a part of the recipe or its alternate —,
`ReplacesItemId` NULL → `Item` — if it is an alternate, the original part in the recipe —, `Quantity` > 0; order line + item unique): when the order is sent
it is written down to the lowest level and **doesn't change**; it is the information of that moment, not a copy of the recipe — there is no link to a recipe line, even if the recipe
changes or its line is deleted, the order isn't affected. `ProductionItem.ItemRecipeId` tells which recipe the order was sent with.
On sending, the parts drop from `Ready`; the list of an uncompleted order is what is reserved; Done puts the product on the shelf, Cancel returns the list to the
shelf (the list stays as history). If an administrator cancels the process (`Cancelled`), its `[Cancelled]` code gives the parts back (since
2026-11-24; one cancelled before stayed reserved until then and is now in no number). Migration: a default "Main" recipe was opened for every item that has parts or production, the lines and orders were
tied to it; the lists of the uncompleted orders were written from the tree of that day and `Ready` was corrected to keep the same total;
no lists were made up for closed orders. Since 2026-11-25 Produce chooses the recipe and alternates when an order is sent, and the Item card writes
an item's recipes as a whole (`StockBook.SetRecipes`: matched by name, one taken off removed from use, the one loop rule `StockBook.IsInside`).
**Recipe extras (user decision 2026-10-23, module migration `0018_recipe_extras.sql`):** `ItemRecipeLine.ScrapPercent`
(`DECIMAL(5,2)`, part scrap: 5% is wasted when cutting a cable), `ItemRecipe.LossPercent` (`DECIMAL(5,2)`, process loss: 100
start, 97 come out good) and `ItemRecipe.StandardSeconds` (`DECIMAL(19,6)`, the cycle time of one piece — one in the item's unit — with this way of making it;
performance will be measured against it). All three NULL = not given; the percentages are between 0 and 100 (100 excluded), the time is greater
than zero (`CK_ItemRecipeLine_ScrapPercent`, `CK_ItemRecipe_LossPercent`, `CK_ItemRecipe_StandardSeconds`). Since 2026-11-24 they are read
when an order is sent (`StockBook.PartsFor`: pieces × per piece ÷ (1 − scrap%) ÷ (1 − loss%), each part's total rounded up to its unit once for
the order); the needed quantity is not stored beyond the sent list. A run's target is the recipe's `StandardSeconds` of that day.

**Units and decimal quantities (user decision 2026-10-23, module migration `0017_units_and_decimals.sql`).** What an item is
counted in is in its own table: `UnitOfMeasure` (`Code` — pcs, kg, m… —, `Name`, `Decimals` 0–6 `CK_UnitOfMeasure_Decimals`,
`IsDeleted`, `CreatedAt`, `UpdatedAt`; the code is unique among the non-deleted ones `UQ_UnitOfMeasure_ActiveCode`). Every item is tied to a unit
(`Item.UnitOfMeasureId`, required; the old text column `Item.Unit` was removed). **Every quantity** of an item is in its own unit — stock, recipe
line, order, purchase order, quote —; the lines have no unit of their own, no unit conversion (like box = 12 pieces). The quantity columns are
`DECIMAL(19,6)`: `Stock.Ready/Embedded`, `ItemRecipeLine`, `ProductionItem` (`Quantity`; the `Ready`, `InProcess` of that day were removed in 0021),
and the `Quantity` of the `ProductionItemPart`, `PurchaseLine`, `SaleLine` and `PurchaseQuote` (today `SupplierPrice`) tables; prices stay `DECIMAL(18,4)`.
The unit says how many decimals a quantity can have (`Decimals`; pcs 0 = whole number): the rule's single place is `UnitOfMeasure.Takes`, in form
tables `ItemLines.Read`, in single fields (production quantity, count, quote) with the same rule. The migration writes the first units (pcs 0; kg, g,
m, cm, mm, l, ml 3), ties the items' text to a unit (a text that isn't a unit becomes its own unit, 3 decimals; empty = pcs) and converts
the columns; no number changes. In live `BPM` all 16 items are pcs. Since 2026-11-25 every form's quantity field is decimal (`Decimal`;
Produce's and the orders' too), checked by the unit's decimals. There is no unit screen: the item card takes the unit by its code (an unknown code is
rejected, a new item isn't saved without a unit, leaving it empty keeps an existing item's unit).

**Brand, model, lot and serial (user decision 2026-10-23, module migration `0019_lots.sql`).** Goal: for a product that comes in for service
years later, finding which brand-model, which lot and which supplier the parts inside it came from.
- `Brand` (`Name` unique among the non-deleted ones `UQ_Brand_ActiveName`; a brand isn't entered twice). On the card `Item.BrandId` and
  `Item.Model` (the manufacturer's model / part no.); a brand + model is one card (`UQ_Item_ActiveBrandModel`).
- `Item.Tracking` (`None` | `Lot` | `Serial`, `CK_Item_Tracking`, default `None`): the item isn't tracked, is tracked by lot, or each of its
  pieces is tracked with its own serial number. `Item.LotPrefix` (the numbers' prefix; cards with the same prefix share the same counter —
  "numbering by product type"; empty = the item's code + "-"), `Item.ShelfLifeDays` (shelf life, days; empty = doesn't spoil, `CK_Item_ShelfLifeDays`).
- `ItemLot`: a lot and a serial are both one row, serial = a lot of one. `Number` is our number, **unique across all items**
  (`UQ_ItemLot_Number`), it can contain letters; the system gives a prefix + a 7-digit sequence (`StockBook`; the counter isn't stored, it is found from the largest
  number carrying the prefix). `SupplierNumber` the manufacturer / supplier number on it, `Quantity` the quantity it was created with
  (`CK_ItemLot_Quantity`), `ExpiresOn` the expiry date (at creation: the package's date typed on Buy's receiving row, else that day + the shelf life),
  `WorkflowStepId` the step that created it. Not stored: the supplier (the step's process `Purchase` → `CompanyId`), the receipt / production date and
  who did it (the step's action), the product's order (the step's process `Production`), the customer (delivery step → `Sale`), the lot's status and what remains.
- **Stock isn't kept lot by lot** (`Stock` didn't change): picking a lot for production and sales isn't required (user decision). What remains in a lot is
  derived: `Quantity` − sent to production − delivered; it is only for suggestions.
- `ProductionItemPart.ItemLotId` (NULL = not picked): which lot the part went to the order from. A part can go from several lots —
  one row per lot (`UQ_ProductionItemPart_ProductionItemId_ItemId_ItemLotId`, rows with a lot) — and at most once without a lot
  (`UQ_ProductionItemPart_NoLot`; the old `(ProductionItemId, ItemId)` uniqueness was removed). The lot must be a lot of that item: the composite
  FK `FK_ProductionItemPart_ItemLotOfItem` (`ItemLotId`, `ItemId`) → `ItemLot` (`Id`, `ItemId`) (`UQ_ItemLot_Id_ItemId`).
- `ItemLotDelivery` (`ItemLotId`, `WorkflowStepId` the delivery step, `Quantity`; step + lot unique): which lot / serial went to whom
  in a sale. Written once.
- **Working now:** on receiving an item with lots (`StockBook.Receive(item, quantity, supplierLot, expiresOn)`), one lot is created for that item at
  that step, for a serial item a serial for each piece, with the supplier's lot number and the package's date typed on the receiving row (only
  `StockBook` writes lots); on production's Done (`StockBook.Produce`) the product's lot / serials are created, the expiry from the shelf life. Serials
  only with whole pieces. The card has the tracking / prefix / shelf life fields; a Sale's delivery row names the serial numbers that leave
  (`ItemLotDelivery`). **Not there yet:** picking lots for production (with the system's suggestion).
- **Trace:** the product's serial no. → `ItemLot` → the Done step → `Production` → `ProductionItem` → `ProductionItemPart` (part, its lot,
  what it replaced if it is an alternate) → the part's `ItemLot` → the receipt step → `Purchase` → `Company`; brand / model on the card. The trace is at the order
  level: if a part went to an order from two lots, it is "one of the two" for that order's products. An exact product-by-product trace
  (`ItemLotComponent`: which part's lot is inside which product) will be added when the scanning form for assembly comes.

**Repair (user decision 2026-10-23, module migration `0020_repairs.sql`).** A product that comes in for service is a **process**: `Repair.Id` is the process's
Id (`FK_Repair_Request`, like `Purchase`/`Sale`/`Production`); its status, opening, who diagnosed it and the closing are in the process's record, the complaint
in the form — not written again in the table.
- `Repair`: `ItemId` the product's model, `ItemLotId` the serial no. / lot (NULL = unknown), `CompanyId` who brought it (NULL = not given;
  whom we sold it to is read from the delivery, the one who brings it can be someone else), `RepairReasonId` a reason other than a part (software, usage, no fault
  found).
- `RepairFault` (one-to-many: several faults in one repair): the faulty part `ItemId` (its brand/model on the card), its lot `ItemLotId`
  (NULL = no label — then it is taken from the product's production list), `RepairReasonId`, `Quantity` (> 0). No uniqueness: the same part
  can be two findings with two reasons.
- `RepairPart`: a part taken from the warehouse for the repair (`ItemId`, `ItemLotId` NULL = not picked, `Quantity` > 0); only
  `StockBook.UseInRepair` writes it — it drops from the shelf in the same transaction (its contents too, as on delivery); if the same part and lot
  are taken again, the row grows (`UQ_RepairPart_RepairId_ItemId_ItemLotId` with a lot, `UQ_RepairPart_NoLot` without).
- `RepairReason`: the reasons, a flat list (the name is unique among the non-deleted ones `UQ_RepairReason_ActiveName`).
- `Item.WarrantyMonths` (warranty, months; NULL = none, `CK_Item_WarrantyMonths`).
- A given lot must be a lot of that item: `FK_Repair_ItemLotOfItem`, `FK_RepairFault_ItemLotOfItem`,
  `FK_RepairPart_ItemLotOfItem` → `ItemLot (Id, ItemId)`.
- Not stored: the warranty status (delivery + `WarrantyMonths`), the product's age, the part's supplier, the fault rates (by part model,
  supplier, product model, period: faulty ÷ those that went into completed productions), the product's contents after the repair (production
  list + findings + parts taken). The repair process, its form and its reports don't exist yet.

**Production log and performance (user decision 2026-10-26, module migration `0021_production_logs.sql`).** `ProductionLog`: who (`UserId` → `Users`)
made how many good pieces (`Quantity`) and how many scrap pieces (`ScrapQuantity`) of an order's item, from when to when (`StartedAt`, `EndedAt`; NULL = going on)
— every work session is a row (`ProductionItemId` → `ProductionItem`). `StandardSeconds` is that day's
target: when the work starts it is written into the row from the order's recipe (`ItemRecipe.StandardSeconds`); even if the recipe changes later, past
performance doesn't change (NULL = the recipe had no target). Rules: the end after the start (`CK_ProductionLog_Ended`), quantities not
negative (`CK_ProductionLog_Quantity`), the target greater than zero (`CK_ProductionLog_StandardSeconds`). The person is in a column because Start / Finish
are page commands and a command has no step (`RunStepId` empty). The single writing gate is `ProductionLogBook` (`Start`: on an open order, with the person
doing the work, now; `Finish`: good + scrap, matching the unit's decimals, at least one second). Not stored: the duration, **performance** =
(good + scrap) × target ÷ duration — the ratio of the totals by item, order, person, day, not an average of percentages —, quality = good
÷ (good + scrap), the quantity made (the total of the logs), what is being made right now (an open log). Stoppages are inside the duration for now. Stock still
goes onto the shelf in one go on the order's Done - the logged good pieces when the runs counted any, else the quantity ordered (question 10, the lead's
working answer). One run of an item at a time (`ProductionLogBook.Start` refuses a second while one is open; `FinishOpen` ends it). Produce's Production
step records the runs (Start run / Finish run, 2026-11-25), the Production report shows the performance; the station / operation column comes with phase 7.

**Stock card master data (user decision 2026-10-26, module migration `0022_item_master.sql`).** There is no item group (user: not needed);
the number prefix stays on the card.
- `ItemUnitConversion` (item, unit, `Factor` > 0; item + unit unique): the item's other units — 1 box = 12 pcs. **Quantities are stored only
  in the item's own unit**; a quantity entered in another unit is converted when it is taken, a line has no unit of its own. The item's own unit
  isn't a row here.
- `ItemBarcode` (item, `Barcode` — unique across all items —, unit NULL = the item's own unit): several barcodes; a barcode's unit
  must be one of the item's other units (`FK_ItemBarcode_UnitOfItem` (`ItemId`, `UnitOfMeasureId`) → `ItemUnitConversion`).
- `TaxRate` (the name unique among the non-deleted ones, `Percentage` 0–100 — `PERCENT` is a reserved word in T-SQL) + `Item.TaxRateId`
  (the item's default tax). Since 0030 (below, "Line taxes") a tax is the company's own, `Percentage` takes four decimals, and the
  purchase and sale lines point to one too.
- `PriceList` (name unique, `Currency`) + `ItemPrice` (list + item unique, `UnitPrice` ≥ 0, in the item's unit): the sales price, only
  today's — a sale keeps its own price on its line (`SaleLine.UnitPrice`), no date column. The purchase price is the supplier's quote
  (`SupplierPrice`); no second purchase price.
- `SupplierItem.LeadTimeDays`, `MinOrderQuantity` (information of the supplier + item, can be left empty, > 0).
- `ItemReorderLevel` (item + warehouse unique, `ReorderLevel` ≥ 0, `ReorderQuantity` > 0 or empty): not in `Stock` because it is a setting.
- `Item.WeightKg`, `LengthMm`, `WidthMm`, `HeightMm` (can be left empty, > 0; `CK_Item_Size`).
- `ItemFile` (the old `ItemImage`, the same model GUID, the table renamed): `Kind` `Image` | `Document`; all of the card's files
  in a single link table. The existing rows became `Image`. The defaults the core gave for `Kind` and `Item.Tracking` (0019) in a table with rows
  were removed (not there on a new installation, the code always writes them).

**Addresses and transfers between warehouses (user decision 2026-10-26, module migration `0023_warehouse_moves.sql`).**
- `Address` (`AddressLine`, `District`, `City`, `Region`, `PostalCode`, `CountryId`; before 0026 `Country` was text): addresses in a single
  table; whatever has an address refers to it and doesn't carry its own address columns. `Warehouse.AddressId` (can be left empty) — a factory's warehouse
  is the factory's address; companies through `CompanyAddress` (below, "Parties").
- `StockTransfer` (Id = the transfer process's Id, `FK_StockTransfer_Request`; `FromWarehouseId`, `ToWarehouseId`, can't be the same) +
  `StockTransferLine` (item, quantity > 0, lot can be left empty; transfer + item + lot unique, once without a lot; the lot is that item's).
  The single writing gate is `StockBook.Transfer`: it takes from one warehouse, adds to the other, writes or grows the line. The transfer process doesn't exist yet.

**Receipt and delivery rows (user decision 2026-10-26, module migration `0024_receipts_and_stock.sql`).** `PurchaseReceipt` (purchase
line + receipt step unique, quantity > 0) and `SaleDelivery` (sale line + delivery step unique, quantity > 0): every
receipt / delivery step of a purchase and a sale writes one record per line (the Receive / Deliver code of the Purchase / Sale processes). Who and when is in the step's
record. "How much of the order has come / gone" is their total, remaining = order quantity − total; not stored. It isn't a general movement
table (it doesn't keep every stock change like the `StockMovement` removed on 2026-10-11), only these two events. Receipts and deliveries before
2026-10-26 stay only in the steps' forms; they weren't made up.

**Parties, address, currency (user decisions 2026-10-26, module migration `0026_parties.sql`).** Customer, supplier and **our own
company** have the same structure: `Company.IsOwnCompany` (exactly one row, `UQ_Company_OwnCompany`); `CK_Company_Kind` is now customer or
supplier or our own company. The company's new columns: `TaxOffice` (tax office; filled in a country that requires it, `TaxNumber` in every
country is the tax / VAT number), `Website`, `OwnerUserId` (the responsible person → `Users`), `PaymentDays` (default payment term, days, 0 = cash in advance;
receivable or payable follows from the document's side: a sale is receivable, a purchase payable — no separate column), `PriceListId` (special sales prices),
`ParentCompanyId` (group company; can't be itself). The country isn't stored on the company, it is read from the billing address.
- `Country` (ISO 3166-1 alpha-2 `Code` unique, `Name`; the migration loads all 249 countries, the names are ASCII: "Turkiye", "Cote d'Ivoire").
- `Currency` (ISO 4217 `Code` unique, `Name`, `Symbol`, `Decimals` 0–4, exactly one `IsDefault`; initially USD (default), EUR, TRY,
  CNY). No exchange rate; when different currencies need to be added up, `CurrencyRate` comes.
- `Contact` (the person themselves: first name, last name, e-mail, phone) + `CompanyContact` (company ↔ person many-to-many, the pair unique: the title at that
  company `JobTitle`, the main contact `IsPrimary` — one among those still at the company —, `LeftAt` if they left; the link stays).
- `CompanyAddress` (company, `AddressId`, `Kind` Billing | Shipping | Other, `Label`, one default per kind): a company's several
  addresses. **An address row doesn't change**: a new address is a new row, the link moves to it; documents keep showing the old address.

**Document groundwork: purchase and sale in the same shape (module migration `0027_trade_documents.sql`).** Header: company, contact `ContactId` (a contact of that
company — composite FK `(CompanyId, ContactId)` → `CompanyContact`), `CurrencyId`, `PaymentDays` (the agreed payment term), `ValidUntil`
(the quote's validity), `ExternalReference` (the customer's / supplier's own number); on a sale also `BillingAddressId`,
`ShippingAddressId`, `OpportunityId`. No address on a purchase: the delivery place is the default warehouse's address. Line: quantity, unit price,
`DiscountPercent`, `TaxPercent` (the value of that day, 0–100; since 0030 the line's `TaxRateId`, below), on a sale `UnitCost` (the cost of that day, for the profit margin). **Totals
aren't stored.** A quote and an order are the same record; the process's step tells which phase it is in. Since 2026-11-25 Buy and Sale write it
from the quote on (a quote, an order waiting for approval and a rejected one are in the reports too); what is on order and to deliver counts
only the ones approved and still open (waiting at Receive goods / Deliver; `OrderProgress.OnOrder` / `ToDeliver`). The currency text (`Currency`) was tied to
its row (`Purchase`, `Sale`, `PriceList`, `SupplierPrice`; all of them were USD in live). `PurchaseQuote` → **`SupplierPrice`**,
`PurchaseQuoteNote` → `SupplierPriceNote` (the same model GUIDs; the key, index and rule names too), `PurchaseLine.QuoteId` →
`SupplierPriceId`. In the code the currency is read from one place: `Inventory/Currencies` (code → row; empty = default).

**Line taxes (owner's decision 2026-11-25, module migration `0030_line_taxes.sql` - one file per database).** The company defines its
own taxes - `TaxRate`, a name it types ("KDV %20", "GST 5%", "Sales tax 8.875%") and `Percentage` `DECIMAL(7,4)` 0–100 (was
`DECIMAL(5,2)`; `CK_TaxRate_Percent` stays) -, no country's tax is built in, and none is required. A line points to its tax:
`PurchaseLine.TaxRateId` and `SaleLine.TaxRateId` (`UNIQUEIDENTIFIER NULL`, NULL = no tax; `FK_PurchaseLine_TaxRateId`,
`FK_SaleLine_TaxRateId` → `TaxRate`, indexes `IX_PurchaseLine_TaxRateId`, `IX_SaleLine_TaxRateId` - the core makes them from the models).
The line keeps no percentage and no name: the rate is the tax's only. **A tax a line uses never changes** - a different name or rate is a
new tax, and the old one is taken out of use (`IsDeleted`; the lines keep it, so an old document reads as it was issued) - the one door
is `Inventory/Taxes` (and its lock `inventory:taxes`, taken by a document's writer too). `TaxPercent` went from both tables;
`CK_PurchaseLine_Terms` is a discount 0–100 and `CK_SaleLine_Terms` that and a cost not negative. The migration moved each line's
percentage into its link: the one tax in use with exactly that rate, else a tax "Tax N%" made for it and already out of use; no
percentage, or 0 with no 0% tax in use, is no tax. On a database made before 0030, SQL Server's 0027 had made the two rules with
`TaxPercent` and PostgreSQL's 0001 too; on a new one they never mention it (0027 checks the column, 0001 makes the end state).
Which lines use which tax, and the tax a line is written with:

```sql
SELECT t."Name", t."Percentage", t."IsDeleted",
       (SELECT COUNT(*) FROM "process"."PurchaseLine" l WHERE l."TaxRateId" = t."Id") AS "PurchaseLines",
       (SELECT COUNT(*) FROM "process"."SaleLine" l WHERE l."TaxRateId" = t."Id") AS "SaleLines",
       (SELECT COUNT(*) FROM "process"."Item" i WHERE i."TaxRateId" = t."Id" AND i."IsDeleted" = '0') AS "ItemsWithItAsDefault"
FROM "process"."TaxRate" t
ORDER BY t."IsDeleted", t."Name";
```

**Lead and opportunity (module migration `0028_opportunities.sql`).** `Lead` (person's name and / or company name — one of them required —, job title, e-mail,
phone, source, owner; the outcome of the conversion is on the lead: `ConvertedCompanyId`, `ConvertedContactId`, `ConvertedOpportunityId` —
"converted" is derived from these —; `DisqualifiedAt`, a disqualified lead hasn't turned into anything). `LeadSource` (Web, Referral,
Trade show, Phone, Email, Partner, Other). `Opportunity` (title, company, contact, owner, stage, estimated amount + currency —
if there is an amount, the currency is required —, probability 0–100, expected close, source, loss reason). `OpportunityStage` (order, `Kind` Open |
Won | Lost, default probability; a single funnel: Prospecting 10, Qualification 20, Proposal 50, Negotiation 80, Won 100, Lost 0) —
won / lost is derived from the stage's kind. `OpportunityStageChange` (to which stage, who, when; written once) —
the close date and the time spent in a stage come from here. `OpportunityLostReason` (Price, Competitor, No budget, No decision, Timing, Other).
Belonging to the same company is enforced with composite FKs: the opportunity's contact, the contact and opportunity a lead converted into, a sale's opportunity (`UQ_Opportunity_Id_CompanyId`).

**Activity (module migration `0029_activities.sql`).** A single small table `CompanyActivity` (kind, company or lead — one of them required —, contact,
opportunity, the doer `UserId`, subject, note, planned `DueAt`, done `DoneAt`) + `ActivityType` (Call, Visit, Email, Note, Task). Shared for customers
and suppliers. The contact and the opportunity must be the company's (composite FKs). Meetings in chat aren't copied here.

**Deliberately left out:** exchange rate, credit limit, contact roles on an opportunity, a support ticket table (a product return is
`Repair`, a general complaint is a process or work tracking), contract, campaign, sector / tag, quote line groups, a copy of the product name on the line,
invoice / collection. The screens and forms don't exist yet; the Buy / Sale / Quote forms still write a 3-letter currency.

## Common queries

```sql
-- Process data models and their tables (generated at API startup)
SELECT m.ModelId, m.TableName, m.CreatedAt, m.UpdatedAt,
       (SELECT COUNT(*) FROM sys.columns c WHERE c.object_id = OBJECT_ID(N'process.' + QUOTENAME(m.TableName))) AS ColumnCount
FROM process.DataModels m ORDER BY m.TableName;

-- Waiting tasks visible to me: the assignment rule on the template step is resolved at query time
SELECT s.Id, t.Name AS Flow, ts.Name AS Step, s.CreatedAt
FROM dbo.WorkflowSteps s
JOIN dbo.TemplateWorkflowSteps ts ON ts.Id = s.TemplateWorkflowStepId
JOIN dbo.WorkflowInstances i      ON i.Id = s.WorkflowInstanceId
JOIN dbo.TemplateWorkflows t      ON t.Id = i.TemplateWorkflowId
JOIN dbo.Users me                 ON me.Id = @UserId
LEFT JOIN dbo.Positions myPos     ON myPos.Id = me.PositionId        -- my department comes from my position
LEFT JOIN dbo.Users initiator     ON initiator.Id = i.InitiatorUserId
LEFT JOIN dbo.Positions initPos   ON initPos.Id = initiator.PositionId
WHERE s.WorkflowStepActionId IS NULL      -- no action taken = waiting
  AND i.Status = N'Running'
  AND EXISTS (                            -- one of the step's targets matches me
    SELECT 1 FROM dbo.Assignees a
    WHERE a.AssignmentId = ts.AssignmentId AND a.IsExcluded = 0   -- (excluded rows also take people out; ignored here)
      AND (
           (a.AssigneeType = N'User'              AND a.UserId = me.Id)
        OR (a.AssigneeType = N'Position'          AND a.PositionId = me.PositionId)
        OR (a.AssigneeType = N'Department'        AND a.DepartmentId = myPos.DepartmentId)
        OR (a.AssigneeType = N'DepartmentManager' AND EXISTS (
                SELECT 1 FROM dbo.Departments d
                WHERE d.Id = a.DepartmentId AND d.ManagerUserId = me.Id))
        OR (a.AssigneeType = N'InitiatorManager'  AND me.PositionId = initPos.ManagerPositionId)
        OR (a.AssigneeType = N'Initiator'         AND i.InitiatorUserId = me.Id)));

-- Candidate transitions after an action (the conditions are in C#; the engine opens a task at the target of each matching one)
SELECT Id AS TransitionId, ToStepId
FROM dbo.TemplateWorkflowTransitions
WHERE FromStepId = @TemplateStepId
  AND TemplateWorkflowStepActionId = @ChosenActionId;

-- Is the user on this rule's list? (an excluded row wins; the admin also has every permission)
WITH hit AS (
    SELECT a.IsExcluded
    FROM dbo.Permissions r
    JOIN dbo.Assignees a      ON a.AssignmentId = r.AssignmentId
    JOIN dbo.Users u          ON u.Id = @UserId
    LEFT JOIN dbo.Positions p ON p.Id = u.PositionId              -- the department comes through the position
    WHERE r.Id = @PermissionId
      AND (   (a.AssigneeType = N'User'       AND a.UserId = u.Id)
           OR (a.AssigneeType = N'Position'   AND a.PositionId = u.PositionId)
           OR (a.AssigneeType = N'Department' AND a.DepartmentId = p.DepartmentId)))
SELECT CASE WHEN EXISTS (SELECT 1 FROM hit WHERE IsExcluded = 1) THEN 0
            WHEN EXISTS (SELECT 1 FROM hit) THEN 1
            ELSE 0 END AS Allowed;
```

## Deliberately out of scope

- The role/group concept — permissions are assigned directly; if a need to "hand out the same set of permissions
  in bulk" arises later, a `Roles` layer can be added in between.
- Notifications (e-mail/in-app) — to be added as a separate table/queue.
- Custom form tables per process — for now `WorkflowInstances.FormData`
  (JSON, checked with `ISJSON`); if form schema management is needed, it is designed separately.
- Parallel approval ("one/all of 3 people") — not in the model; if needed, a rule column is added to the template
  step and several `WorkflowSteps` rows are generated from the same template
  step.
