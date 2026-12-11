namespace App.Persistence.Engines
{
    /// <summary>
    /// The part of the first migration (schema version 55, 2026-11-02) that the model cannot say, written once in SQL every
    /// database runs (names in double quotes, plain text, no schema): the keys over two columns and the rows a new database
    /// starts with. Each engine's Baseline migration runs it; the triggers and the sequence are in the migration itself.
    /// </summary>
    public static class BaselineSql
    {
        /// <summary>
        /// The keys that make a row point to a row of the same project (or field). The model knows them by their first column
        /// (AppDbContext.cs), so EF keeps working as before; the database checks both columns.
        /// </summary>
        public const string CompositeKeys = """
            ALTER TABLE "ProjectBoardColumnStatuses" ADD CONSTRAINT "FK_ProjBoardColumnStatuses_Column"
                FOREIGN KEY ("ProjectBoardColumnId", "ProjectId") REFERENCES "ProjectBoardColumns" ("Id", "ProjectId");
            ALTER TABLE "ProjectTicketFieldValues" ADD CONSTRAINT "FK_ProjTicketFieldValues_Option"
                FOREIGN KEY ("TicketFieldId", "TicketFieldOptionId") REFERENCES "TicketFieldOptions" ("TicketFieldId", "Id");
            ALTER TABLE "ProjectTicketTypes" ADD CONSTRAINT "FK_ProjTicketTypes_Workflow"
                FOREIGN KEY ("TicketWorkflowId", "ProjectId") REFERENCES "TicketWorkflows" ("Id", "ProjectId");
            ALTER TABLE "ProjectTickets" ADD CONSTRAINT "FK_ProjTickets_ProjectType"
                FOREIGN KEY ("ProjectId", "TicketTypeId") REFERENCES "ProjectTicketTypes" ("ProjectId", "TicketTypeId");
            ALTER TABLE "ProjectTickets" ADD CONSTRAINT "FK_ProjTickets_Sprint"
                FOREIGN KEY ("ProjectSprintId", "ProjectId") REFERENCES "ProjectSprints" ("Id", "ProjectId");
            """;

        /// <summary>Dropping them first lets the tables go in any order (the baseline's Down).</summary>
        public const string DropCompositeKeys = """
            ALTER TABLE "ProjectBoardColumnStatuses" DROP CONSTRAINT "FK_ProjBoardColumnStatuses_Column";
            ALTER TABLE "ProjectTicketFieldValues" DROP CONSTRAINT "FK_ProjTicketFieldValues_Option";
            ALTER TABLE "ProjectTicketTypes" DROP CONSTRAINT "FK_ProjTicketTypes_Workflow";
            ALTER TABLE "ProjectTickets" DROP CONSTRAINT "FK_ProjTickets_ProjectType";
            ALTER TABLE "ProjectTickets" DROP CONSTRAINT "FK_ProjTickets_Sprint";
            """;

        /// <summary>
        /// The rows a new database starts with: the step timer and the assistant (Actors); the permission codes the code checks
        /// (a contract: a new code comes with its PermissionCodes entry); work tracking's defaults (Jira's: types, priorities,
        /// link types and the "Software workflow", where every status is reached from every status).
        /// </summary>
        public const string Rows = """
            INSERT INTO "Actors" ("ActorType") VALUES ('Timer');
            INSERT INTO "Actors" ("Id", "ActorType") VALUES ('c0a1e5d2-4b7f-4e36-9a18-2f6d3b7c8e01', 'Assistant');
            INSERT INTO "Permissions" ("Code") VALUES ('admin'), ('workflow.design'), ('project.browse'), ('project.work'), ('project.admin');
            INSERT INTO "TicketTypes" ("Name", "Kind", "SortOrder") VALUES
                ('Epic', 'Epic', 1), ('Story', 'Standard', 2), ('Task', 'Standard', 3), ('Bug', 'Standard', 4), ('Sub-task', 'SubTask', 5);
            INSERT INTO "TicketPriorities" ("Name", "SortOrder") VALUES
                ('Highest', 1), ('High', 2), ('Medium', 3), ('Low', 4), ('Lowest', 5);
            INSERT INTO "TicketLinkTypes" ("OutwardName", "InwardName") VALUES
                ('blocks', 'is blocked by'), ('relates to', 'relates to'), ('duplicates', 'is duplicated by'), ('clones', 'is cloned by');
            INSERT INTO "TicketStatuses" ("Id", "Name", "Category") VALUES
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01', 'To Do', 'ToDo'),
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f02', 'In Progress', 'InProgress'),
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f03', 'In Review', 'InProgress'),
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04', 'Done', 'Done');
            INSERT INTO "TicketWorkflows" ("Id", "Name", "InitialStatusId") VALUES
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f10', 'Software workflow', '4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01');
            INSERT INTO "TicketWorkflowTransitions" ("TicketWorkflowId", "Name", "FromStatusId", "ToStatusId") VALUES
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f10', 'To Do', NULL, '4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01'),
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f10', 'In Progress', NULL, '4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f02'),
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f10', 'In Review', NULL, '4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f03'),
                ('4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f10', 'Done', NULL, '4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04');
            """;
    }
}
