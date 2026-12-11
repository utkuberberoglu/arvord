/* ============================================================================
   Migration 0023: Administrators in one position; no default in permission rules
   ----------------------------------------------------------------------------
   User decision (2026-10-04):
   1) Admin = the person sitting in the "Administrator" position. Being the
      administrator position is not a new column: the 'admin' rule is given to
      that position (PositionPermissions). The position can't be deleted or
      taken out of the chart, and its last person can't leave (the application
      enforces it). Today's person-level admins move to this position (their old
      positions become empty); the other admin rows are deleted.
   2) A rule starts from "nobody": whoever is in the list has it, admins always.
      The "Everyone" option was removed, Permissions.IsOpenByDefault became
      unnecessary and is dropped. If there is a rule open to everyone (not
      expected) the behaviour is kept: an allow row is written for every active
      department that has no exception.
   The position is put in the root department (if there is one); otherwise it starts outside the chart.
   Customer data impact: person-level admins move to the Administrator position
   (their old positions become empty, assignments bound to that position no
   longer fall to them); if there is a permission rule open to everyone, every
   active department gets an allow.
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 23)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

-- 1) The Administrator position and the administrators
DECLARE @Admin UNIQUEIDENTIFIER = (SELECT Id FROM dbo.Permissions WHERE Code = N'admin' AND TemplateWorkflowId IS NULL);
DECLARE @Position UNIQUEIDENTIFIER = (SELECT Id FROM dbo.Positions WHERE Name = N'Administrator' AND IsActive = 1);
IF @Position IS NULL
BEGIN
    SET @Position = NEWID();
    INSERT INTO dbo.Positions (Id, Name, DepartmentId)
    VALUES (@Position, N'Administrator', (SELECT Id FROM dbo.Departments WHERE IsRoot = 1 AND IsActive = 1));
END

UPDATE u SET PositionId = @Position, UpdatedAt = SYSUTCDATETIME()
FROM dbo.Users u
JOIN dbo.UserPermissions g ON g.UserId = u.Id AND g.PermissionId = @Admin AND g.IsGranted = 1
WHERE u.IsActive = 1;

DELETE FROM dbo.UserPermissions       WHERE PermissionId = @Admin;
DELETE FROM dbo.PositionPermissions   WHERE PermissionId = @Admin;
DELETE FROM dbo.DepartmentPermissions WHERE PermissionId = @Admin;
INSERT INTO dbo.PositionPermissions (PositionId, PermissionId, IsGranted) VALUES (@Position, @Admin, 1);
GO

-- 2) Rules open to everyone are turned into department grants, then the column is dropped
EXEC(N'
INSERT INTO dbo.DepartmentPermissions (DepartmentId, PermissionId, IsGranted)
SELECT d.Id, p.Id, 1
FROM dbo.Permissions p
CROSS JOIN dbo.Departments d
WHERE p.IsOpenByDefault = 1 AND d.IsActive = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.DepartmentPermissions x WHERE x.DepartmentId = d.Id AND x.PermissionId = p.Id);');

ALTER TABLE dbo.Permissions DROP CONSTRAINT DF_Permissions_IsOpenByDefault;
ALTER TABLE dbo.Permissions DROP COLUMN IsOpenByDefault;
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (23, N'Administrator position; Permissions.IsOpenByDefault removed');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
