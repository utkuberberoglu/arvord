using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// Words find tickets (2026-11-06): ProjectTickets.SearchText and ProjectTicketComments.SearchText, read by the GIN
    /// indexes the API makes at start (EnsureSearch). And a unique index counts empty values as equal, as on SQL Server
    /// (PostgreSqlEngine.ConfigureModel): until now a second general rule of a code, two company workflows of one name or
    /// two top-level fields of one code could be written on PostgreSQL.
    /// Customer data impact: every ticket's and comment's search text is filled. Rows such an index now refuses, should
    /// any exist, are resolved first: a repeated assignee row (the denying one is kept), a repeated permission rule or
    /// transition (the first is kept) are removed; a repeated workflow name, transition name or field code gets a number.
    /// </summary>
    public partial class TicketSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_TicketWfTransitions_FromName",
                table: "TicketWorkflowTransitions");

            migrationBuilder.DropIndex(
                name: "UQ_TicketWfTransitions_FromTo",
                table: "TicketWorkflowTransitions");

            migrationBuilder.DropIndex(
                name: "UQ_TicketWorkflows_ActiveName",
                table: "TicketWorkflows");

            migrationBuilder.DropIndex(
                name: "UQ_TplWfFields_ActiveCode",
                table: "TemplateWorkflowFields");

            migrationBuilder.DropIndex(
                name: "UQ_Permissions_CodeScope",
                table: "Permissions");

            migrationBuilder.DropIndex(
                name: "UQ_Channels_Name",
                table: "Channels");

            migrationBuilder.DropIndex(
                name: "UQ_Assignees_Target",
                table: "Assignees");

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                table: "ProjectTickets",
                type: "text",
                nullable: true,
                collation: "ci");

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                table: "ProjectTicketComments",
                type: "text",
                nullable: true,
                collation: "ci");

            // The texts there are, as TicketSearchText makes them (SearchText.Normalize: the Turkish I's as i, lower case).
            migrationBuilder.Sql("UPDATE \"ProjectTickets\" SET \"SearchText\" = NULLIF(lower(btrim(replace(replace(replace(concat(\"Title\", ' ', \"Description\") COLLATE \"C\", 'İ', 'i'), 'I', 'i'), 'ı', 'i'))), '')");
            migrationBuilder.Sql("UPDATE \"ProjectTicketComments\" SET \"SearchText\" = NULLIF(lower(btrim(replace(replace(replace(\"Body\" COLLATE \"C\", 'İ', 'i'), 'I', 'i'), 'ı', 'i'))), '')");

            // What the indexes below refuse from now on, should a database have it: resolved before they are made.
            migrationBuilder.Sql("""
                DELETE FROM "Assignees" a USING "Assignees" b
                WHERE a."AssignmentId" = b."AssignmentId" AND a."AssigneeType" = b."AssigneeType"
                  AND a."UserId" IS NOT DISTINCT FROM b."UserId" AND a."PositionId" IS NOT DISTINCT FROM b."PositionId"
                  AND a."DepartmentId" IS NOT DISTINCT FROM b."DepartmentId"
                  AND (b."IsExcluded" > a."IsExcluded" OR (b."IsExcluded" = a."IsExcluded" AND b."Id" < a."Id"))
                """);
            migrationBuilder.Sql("""
                DELETE FROM "Permissions" a USING "Permissions" b
                WHERE a."Code" = b."Code" AND a."TemplateWorkflowId" IS NOT DISTINCT FROM b."TemplateWorkflowId"
                  AND a."ProjectId" IS NOT DISTINCT FROM b."ProjectId" AND b."Id" < a."Id"
                """);
            migrationBuilder.Sql("""
                DELETE FROM "TicketWorkflowTransitions" a USING "TicketWorkflowTransitions" b
                WHERE a."TicketWorkflowId" = b."TicketWorkflowId" AND a."FromStatusId" IS NOT DISTINCT FROM b."FromStatusId"
                  AND a."ToStatusId" = b."ToStatusId" AND b."Id" < a."Id"
                """);
            migrationBuilder.Sql("""
                UPDATE "TicketWorkflowTransitions" t SET "Name" = t."Name" || ' (' || d.n || ')'
                FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "TicketWorkflowId", "FromStatusId", "Name" ORDER BY "Id") - 1 AS n
                      FROM "TicketWorkflowTransitions") d
                WHERE d."Id" = t."Id" AND d.n > 0
                """);
            migrationBuilder.Sql("""
                UPDATE "TicketWorkflows" w SET "Name" = w."Name" || ' (' || d.n || ')'
                FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "ProjectId", "Name" ORDER BY "Id") - 1 AS n
                      FROM "TicketWorkflows" WHERE "IsDeleted" = FALSE) d
                WHERE d."Id" = w."Id" AND d.n > 0
                """);
            migrationBuilder.Sql("""
                UPDATE "TemplateWorkflowFields" f SET "Code" = f."Code" || '_' || d.n
                FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "TemplateWorkflowId", "ParentFieldId", "Code" ORDER BY "Id") - 1 AS n
                      FROM "TemplateWorkflowFields" WHERE "IsDeleted" = FALSE) d
                WHERE d."Id" = f."Id" AND d.n > 0
                """);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfTransitions_FromName",
                table: "TicketWorkflowTransitions",
                columns: new[] { "TicketWorkflowId", "FromStatusId", "Name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfTransitions_FromTo",
                table: "TicketWorkflowTransitions",
                columns: new[] { "TicketWorkflowId", "FromStatusId", "ToStatusId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWorkflows_ActiveName",
                table: "TicketWorkflows",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfFields_ActiveCode",
                table: "TemplateWorkflowFields",
                columns: new[] { "TemplateWorkflowId", "ParentFieldId", "Code" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_Permissions_CodeScope",
                table: "Permissions",
                columns: new[] { "Code", "TemplateWorkflowId", "ProjectId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_Channels_Name",
                table: "Channels",
                column: "Name",
                unique: true,
                filter: "\"Name\" IS NOT NULL")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_Assignees_Target",
                table: "Assignees",
                columns: new[] { "AssignmentId", "AssigneeType", "UserId", "PositionId", "DepartmentId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_TicketWfTransitions_FromName",
                table: "TicketWorkflowTransitions");

            migrationBuilder.DropIndex(
                name: "UQ_TicketWfTransitions_FromTo",
                table: "TicketWorkflowTransitions");

            migrationBuilder.DropIndex(
                name: "UQ_TicketWorkflows_ActiveName",
                table: "TicketWorkflows");

            migrationBuilder.DropIndex(
                name: "UQ_TplWfFields_ActiveCode",
                table: "TemplateWorkflowFields");

            migrationBuilder.DropIndex(
                name: "UQ_Permissions_CodeScope",
                table: "Permissions");

            migrationBuilder.DropIndex(
                name: "UQ_Channels_Name",
                table: "Channels");

            migrationBuilder.DropIndex(
                name: "UQ_Assignees_Target",
                table: "Assignees");

            migrationBuilder.DropColumn(
                name: "SearchText",
                table: "ProjectTickets");

            migrationBuilder.DropColumn(
                name: "SearchText",
                table: "ProjectTicketComments");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfTransitions_FromName",
                table: "TicketWorkflowTransitions",
                columns: new[] { "TicketWorkflowId", "FromStatusId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfTransitions_FromTo",
                table: "TicketWorkflowTransitions",
                columns: new[] { "TicketWorkflowId", "FromStatusId", "ToStatusId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWorkflows_ActiveName",
                table: "TicketWorkflows",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfFields_ActiveCode",
                table: "TemplateWorkflowFields",
                columns: new[] { "TemplateWorkflowId", "ParentFieldId", "Code" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_Permissions_CodeScope",
                table: "Permissions",
                columns: new[] { "Code", "TemplateWorkflowId", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Channels_Name",
                table: "Channels",
                column: "Name",
                unique: true,
                filter: "\"Name\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_Assignees_Target",
                table: "Assignees",
                columns: new[] { "AssignmentId", "AssigneeType", "UserId", "PositionId", "DepartmentId" },
                unique: true);
        }
    }
}
