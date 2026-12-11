/* ============================================================================
   Migration 0027: Permissions in assignments (Permissions.AssignmentId)
   ----------------------------------------------------------------------------
   User decision (2026-10-07): the "who" of a permission rule is an assignment too.
   Permissions.AssignmentId points to the rule's list (NULL = nobody); the list
   is made of person, position or department rows, IsExcluded = 1 takes the
   permission away from that row's people (the old IsGranted = 0).
   Data: the UserPermissions / PositionPermissions / DepartmentPermissions
   rows move to one assignment per rule (IsExcluded = 1 - IsGranted); the
   three old tables are dropped.
   Customer data impact: the grants stay the same. A taken-away permission
   (IsGranted = 0) now always wins: a permission that used to be taken away from
   a department but given to a person or position inside it is now taken away
   from that person too. If there is such a rule, add the people/positions
   instead of the department on the Permissions screen.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 27)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Permissions ADD AssignmentId UNIQUEIDENTIFIER NULL;
GO

ALTER TABLE dbo.Permissions ADD CONSTRAINT FK_Permissions_Assignment
    FOREIGN KEY (AssignmentId) REFERENCES dbo.Assignments (Id);
GO

-- Data: one assignment per rule. The old tables are read through dynamic SQL: an applied database doesn't have them.
EXEC(N'
DECLARE @Map TABLE (PermissionId UNIQUEIDENTIFIER PRIMARY KEY, AssignmentId UNIQUEIDENTIFIER NOT NULL);
INSERT INTO @Map (PermissionId, AssignmentId)
SELECT p.Id, NEWID()
FROM dbo.Permissions p
WHERE EXISTS (SELECT 1 FROM dbo.UserPermissions g WHERE g.PermissionId = p.Id)
   OR EXISTS (SELECT 1 FROM dbo.PositionPermissions g WHERE g.PermissionId = p.Id)
   OR EXISTS (SELECT 1 FROM dbo.DepartmentPermissions g WHERE g.PermissionId = p.Id);

INSERT INTO dbo.Assignments (Id) SELECT AssignmentId FROM @Map;

INSERT INTO dbo.Assignees (AssignmentId, AssigneeType, UserId, IsExcluded, CreatedAt)
SELECT m.AssignmentId, N''User'', g.UserId, 1 - g.IsGranted, g.CreatedAt
FROM dbo.UserPermissions g JOIN @Map m ON m.PermissionId = g.PermissionId;

INSERT INTO dbo.Assignees (AssignmentId, AssigneeType, PositionId, IsExcluded, CreatedAt)
SELECT m.AssignmentId, N''Position'', g.PositionId, 1 - g.IsGranted, g.CreatedAt
FROM dbo.PositionPermissions g JOIN @Map m ON m.PermissionId = g.PermissionId;

INSERT INTO dbo.Assignees (AssignmentId, AssigneeType, DepartmentId, IsExcluded, CreatedAt)
SELECT m.AssignmentId, N''Department'', g.DepartmentId, 1 - g.IsGranted, g.CreatedAt
FROM dbo.DepartmentPermissions g JOIN @Map m ON m.PermissionId = g.PermissionId;

UPDATE p SET AssignmentId = m.AssignmentId
FROM dbo.Permissions p JOIN @Map m ON m.PermissionId = p.Id;');
GO

DROP TABLE dbo.UserPermissions;
DROP TABLE dbo.PositionPermissions;
DROP TABLE dbo.DepartmentPermissions;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (27, N'Permissions in assignments: Permissions.AssignmentId; User/Position/DepartmentPermissions removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
