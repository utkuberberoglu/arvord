/* ============================================================================
   Sample data: organization and permissions
   ----------------------------------------------------------------------------
   Purpose: to show how the schema is used. Written once for both databases
   (SQL that SQL Server and PostgreSQL both run: names in double quotes, yes/no as
   '0' / '1', the Ids as fixed GUIDs so the rows can be linked).
   Run it once, after the API's first start (the API makes the tables and the
   first administrator):
     SQL Server:  sqlcmd -S <server> -d <database> -I -b -i db\sample-organization.sql
     PostgreSQL:  psql -h <host> -U <user> -d <database> -v ON_ERROR_STOP=1 -f db/sample-organization.sql
   (-I: SQL Server reads "Name" as a name only with QUOTED_IDENTIFIER ON.)
   The first administrator's e-mail must not be one of these people's.
   The people have no password: the administrator gives them their sign-in links
   from the Organization screen (Copy sign-in link).
   ============================================================================ */

BEGIN TRANSACTION;

-- ---------------------------------------------------------------------------
-- Organization
-- ---------------------------------------------------------------------------
INSERT INTO "Departments" ("Id", "Name", "IsRoot") VALUES ('86a03fb2-5ec7-412e-9c59-acbf12c38bf0', 'General Management', '1');
INSERT INTO "Departments" ("Id", "Name", "ParentDepartmentId") VALUES ('7da2f453-846b-4199-9e97-36c64cd01e40', 'Human Resources', '86a03fb2-5ec7-412e-9c59-acbf12c38bf0');
INSERT INTO "Departments" ("Id", "Name", "ParentDepartmentId") VALUES ('247d55b2-1f57-4bde-a727-0ccb36ae6ec8', 'Software', '86a03fb2-5ec7-412e-9c59-acbf12c38bf0');

-- The Administrator position the API opened at its first start (outside the chart while there was no root) comes to
-- the root department.
UPDATE "Positions" SET "DepartmentId" = '86a03fb2-5ec7-412e-9c59-acbf12c38bf0'
WHERE "DepartmentId" IS NULL AND "IsDeleted" = '0' AND "Id" IN (
    SELECT a."PositionId" FROM "Assignees" a
    JOIN "Permissions" r ON r."AssignmentId" = a."AssignmentId" AND r."Code" = 'admin' AND r."TemplateWorkflowId" IS NULL
    WHERE a."AssigneeType" = 'Position' AND a."IsExcluded" = '0');

INSERT INTO "Positions" ("Id", "Name", "DepartmentId") VALUES ('9ac8b005-3a82-4693-a8dc-7407530e45c6', 'General Manager', '86a03fb2-5ec7-412e-9c59-acbf12c38bf0');
INSERT INTO "Positions" ("Id", "Name", "DepartmentId", "ManagerPositionId") VALUES ('67c2b9a8-9168-472d-bb2d-3f9bf3844084', 'HR Specialist', '7da2f453-846b-4199-9e97-36c64cd01e40', '9ac8b005-3a82-4693-a8dc-7407530e45c6');
INSERT INTO "Positions" ("Id", "Name", "DepartmentId", "ManagerPositionId") VALUES ('344ef162-e774-42ec-975f-42b2263c6fcb', 'Software Manager', '247d55b2-1f57-4bde-a727-0ccb36ae6ec8', '9ac8b005-3a82-4693-a8dc-7407530e45c6');
INSERT INTO "Positions" ("Id", "Name", "DepartmentId", "ManagerPositionId") VALUES ('3a988adc-298a-4462-8d1d-911035877c37', 'Software Specialist', '247d55b2-1f57-4bde-a727-0ccb36ae6ec8', '344ef162-e774-42ec-975f-42b2263c6fcb');

-- A person's number comes from Actors. The department is not given separately; it comes from the position.
INSERT INTO "Actors" ("Id", "ActorType") VALUES
    ('e116690c-fec0-4828-b4a6-b0c91168d6f3', 'User'), ('e3edad94-5d9f-4ea5-8271-e6a2ab69a1b9', 'User'),
    ('ec4611c7-07d0-401c-9288-c4691b36f55c', 'User'), ('2cdc2abe-6142-4123-af92-3b12ff3ace04', 'User');

INSERT INTO "Users" ("Id", "Email", "SecurityStamp", "FirstName", "LastName", "PositionId") VALUES
    ('e116690c-fec0-4828-b4a6-b0c91168d6f3', 'charlotte.hughes@example.com', '07344ce10f304577865c994cb16c4a68', 'Charlotte', 'Hughes', '9ac8b005-3a82-4693-a8dc-7407530e45c6'),
    ('e3edad94-5d9f-4ea5-8271-e6a2ab69a1b9', 'oliver.bennett@example.com', '3a2c5fafb9094bcd84480a75f584822d', 'Oliver', 'Bennett', '67c2b9a8-9168-472d-bb2d-3f9bf3844084'),
    ('ec4611c7-07d0-401c-9288-c4691b36f55c', 'james.whitaker@example.com', '4e1934b0c8974228bd9fbdc3ff70af91', 'James', 'Whitaker', '344ef162-e774-42ec-975f-42b2263c6fcb'),
    ('2cdc2abe-6142-4123-af92-3b12ff3ace04', 'amelia.clarke@example.com', '5d29c99861844d03bce9085a75b95a08', 'Amelia', 'Clarke', '3a988adc-298a-4462-8d1d-911035877c37');

-- Department managers
UPDATE "Departments" SET "ManagerUserId" = 'e116690c-fec0-4828-b4a6-b0c91168d6f3' WHERE "Id" = '86a03fb2-5ec7-412e-9c59-acbf12c38bf0';
UPDATE "Departments" SET "ManagerUserId" = 'e116690c-fec0-4828-b4a6-b0c91168d6f3' WHERE "Id" = '7da2f453-846b-4199-9e97-36c64cd01e40';
UPDATE "Departments" SET "ManagerUserId" = 'ec4611c7-07d0-401c-9288-c4691b36f55c' WHERE "Id" = '247d55b2-1f57-4bde-a727-0ccb36ae6ec8';

-- ---------------------------------------------------------------------------
-- Permissions: an example of giving one
-- ---------------------------------------------------------------------------
-- The permission codes come with the database (its first migration); here one is only given: the right to design flows
-- goes to the Software Manager position (one row in the rule's assignment). Who may start a process is its start step's
-- list; there is no sample process.
INSERT INTO "Assignments" ("Id") VALUES ('b9be05f8-f080-40f3-9493-0dc5365cfff1');
UPDATE "Permissions" SET "AssignmentId" = 'b9be05f8-f080-40f3-9493-0dc5365cfff1'
WHERE "Code" = 'workflow.design' AND "TemplateWorkflowId" IS NULL AND "ProjectId" IS NULL;
INSERT INTO "Assignees" ("Id", "AssignmentId", "AssigneeType", "PositionId")
VALUES ('693f46b8-4304-4c01-bcc4-60f515e333f7', 'b9be05f8-f080-40f3-9493-0dc5365cfff1', 'Position', '344ef162-e774-42ec-975f-42b2263c6fcb');

COMMIT TRANSACTION;
