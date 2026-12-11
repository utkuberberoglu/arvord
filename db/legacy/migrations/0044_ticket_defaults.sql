/* ============================================================================
   Migration 0044: Work tracking - initial data and permission codes (data only)
   ----------------------------------------------------------------------------
   User decision (2026-10-13): work tracking comes ready to use on the first
   install (Jira's defaults). No table or column changes; only rows are added:
     - the general rule of three permission codes: project.browse, project.work,
       project.admin (their lists are empty: nobody except the admins and the project leads);
     - definitions, only if their tables are empty: ticket types, priorities,
       statuses, one workflow ("Software workflow": every status can be reached
       from every status, a card can be dragged to every column) and link types.
   The admin can change all of them later (Ticket settings).
   Customer data impact: none (initial rows in empty tables; no existing row changes).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 44)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

-- Permission codes (together with PermissionCodes): the general rule, with an empty list.
INSERT INTO dbo.Permissions (Code)
SELECT v.Code
FROM (VALUES (N'project.browse'), (N'project.work'), (N'project.admin')) AS v (Code)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Permissions p
                  WHERE p.Code = v.Code AND p.TemplateWorkflowId IS NULL AND p.ProjectId IS NULL);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.TicketTypes)
    INSERT INTO dbo.TicketTypes (Name, Kind, SortOrder) VALUES
        (N'Epic', N'Epic', 1),
        (N'Story', N'Standard', 2),
        (N'Task', N'Standard', 3),
        (N'Bug', N'Standard', 4),
        (N'Sub-task', N'SubTask', 5);

IF NOT EXISTS (SELECT 1 FROM dbo.TicketPriorities)
    INSERT INTO dbo.TicketPriorities (Name, SortOrder) VALUES
        (N'Highest', 1), (N'High', 2), (N'Medium', 3), (N'Low', 4), (N'Lowest', 5);

IF NOT EXISTS (SELECT 1 FROM dbo.TicketLinkTypes)
    INSERT INTO dbo.TicketLinkTypes (OutwardName, InwardName) VALUES
        (N'blocks', N'is blocked by'),
        (N'relates to', N'relates to'),
        (N'duplicates', N'is duplicated by'),
        (N'clones', N'is cloned by');
GO

-- The statuses and the workflow that uses them, together (if both are empty).
IF NOT EXISTS (SELECT 1 FROM dbo.TicketStatuses) AND NOT EXISTS (SELECT 1 FROM dbo.TicketWorkflows)
BEGIN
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

    -- FromStatusId NULL = from any status; the transition's name is shown on the button and where the card is dropped on the board.
    INSERT INTO dbo.TicketWorkflowTransitions (TicketWorkflowId, Name, FromStatusId, ToStatusId) VALUES
        (@flow, N'To Do', NULL, @todo),
        (@flow, N'In Progress', NULL, @progress),
        (@flow, N'In Review', NULL, @review),
        (@flow, N'Done', NULL, @done);
END
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (44, N'Work tracking initial data: types, priorities, statuses, flow, link types; project.* permission codes');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
