using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// The two project kinds (2026-11-06, the work tracker at full parity, P1b): a project's ticket types, their workflows
    /// and their fields are a setup's (TicketSetups, TicketSetupTypes, TicketSetupFields; until now ProjectTicketTypes and
    /// ProjectTicketTypeFields). A shared-setup project points to a company setup (Projects.TicketSetupId); an independent
    /// one uses its own (TicketSetups.ProjectId). A type, a status or a field may be a project's own (ProjectId).
    /// Customer data impact: every project becomes an independent one with a setup of its own holding exactly its types,
    /// workflows and fields - nothing it does changes, no ticket is touched. A company setup "Standard setup" (every company
    /// type, the "Software workflow") is added for shared-setup projects.
    /// </summary>
    public partial class TicketSetups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_TicketTypes_ActiveName",
                table: "TicketTypes");

            migrationBuilder.DropIndex(
                name: "UQ_TicketStatuses_ActiveName",
                table: "TicketStatuses");

            migrationBuilder.DropIndex(
                name: "UQ_TicketFields_ActiveName",
                table: "TicketFields");

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "TicketTypes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "TicketStatuses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "TicketFields",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TicketSetupId",
                table: "Projects",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TicketSetups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketSetups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketSetups_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketSetupTypes",
                columns: table => new
                {
                    TicketSetupId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketSetupTypes", x => new { x.TicketSetupId, x.TicketTypeId });
                    table.ForeignKey(
                        name: "FK_TicketSetupTypes_Setup",
                        column: x => x.TicketSetupId,
                        principalTable: "TicketSetups",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketSetupTypes_Type",
                        column: x => x.TicketTypeId,
                        principalTable: "TicketTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketSetupTypes_Workflow",
                        column: x => x.TicketWorkflowId,
                        principalTable: "TicketWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketSetupFields",
                columns: table => new
                {
                    TicketSetupId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketFieldId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsRequired = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketSetupFields", x => new { x.TicketSetupId, x.TicketTypeId, x.TicketFieldId });
                    table.ForeignKey(
                        name: "FK_TicketSetupFields_Field",
                        column: x => x.TicketFieldId,
                        principalTable: "TicketFields",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketSetupFields_SetupType",
                        columns: x => new { x.TicketSetupId, x.TicketTypeId },
                        principalTable: "TicketSetupTypes",
                        principalColumns: new[] { "TicketSetupId", "TicketTypeId" });
                });

            migrationBuilder.CreateIndex(
                name: "UQ_TicketTypes_ActiveName",
                table: "TicketTypes",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketStatuses_ActiveName",
                table: "TicketStatuses",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketFields_ActiveName",
                table: "TicketFields",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketSetups_ActiveName",
                table: "TicketSetups",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketSetups_OwnProject",
                table: "TicketSetups",
                column: "ProjectId",
                unique: true,
                filter: "\"ProjectId\" IS NOT NULL")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_TicketSetupTypes_Workflow",
                table: "TicketSetupTypes",
                column: "TicketWorkflowId");

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Setup",
                table: "Projects",
                column: "TicketSetupId",
                principalTable: "TicketSetups",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketFields_Project",
                table: "TicketFields",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketStatuses_Project",
                table: "TicketStatuses",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketTypes_Project",
                table: "TicketTypes",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id");

            // A ticket's type is the setup's now (a rule of TicketBook): the key that tied it to the project's row goes.
            migrationBuilder.Sql("""ALTER TABLE "ProjectTickets" DROP CONSTRAINT IF EXISTS "FK_ProjTickets_ProjectType" """);

            // Every project gets a setup of its own holding exactly what it had (an independent project, as it worked so far).
            migrationBuilder.Sql("""
                INSERT INTO "TicketSetups" ("Name", "ProjectId", "CreatedAt")
                SELECT p."Name", p."Id", p."CreatedAt" FROM "Projects" p
                """);
            migrationBuilder.Sql("""
                INSERT INTO "TicketSetupTypes" ("TicketSetupId", "TicketTypeId", "TicketWorkflowId", "CreatedAt", "UpdatedAt")
                SELECT s."Id", t."TicketTypeId", t."TicketWorkflowId", t."CreatedAt", t."UpdatedAt"
                FROM "ProjectTicketTypes" t JOIN "TicketSetups" s ON s."ProjectId" = t."ProjectId"
                """);
            migrationBuilder.Sql("""
                INSERT INTO "TicketSetupFields" ("TicketSetupId", "TicketTypeId", "TicketFieldId", "IsRequired", "SortOrder", "CreatedAt", "UpdatedAt")
                SELECT s."Id", f."TicketTypeId", f."TicketFieldId", f."IsRequired", f."SortOrder", f."CreatedAt", f."UpdatedAt"
                FROM "ProjectTicketTypeFields" f JOIN "TicketSetups" s ON s."ProjectId" = f."ProjectId"
                """);

            // The company setup shared-setup projects start with: every company type, following the company's "Software
            // workflow" (found by its name, else the first company workflow).
            migrationBuilder.Sql("""
                DO $$
                DECLARE v_soft uuid;
                BEGIN
                    SELECT "Id" INTO v_soft FROM "TicketWorkflows" WHERE "ProjectId" IS NULL AND "IsDeleted" = FALSE
                        ORDER BY CASE WHEN "Name" = 'Software workflow' THEN 0 ELSE 1 END, "Name" LIMIT 1;
                    IF v_soft IS NOT NULL THEN
                        INSERT INTO "TicketSetups" ("Id", "Name", "Description")
                            VALUES ('6b8d4c30-7e2f-4a3b-9c4d-0e1f2a3b4c01'::uuid, 'Standard setup', 'Every company ticket type, following the Software workflow.');
                        INSERT INTO "TicketSetupTypes" ("TicketSetupId", "TicketTypeId", "TicketWorkflowId")
                            SELECT '6b8d4c30-7e2f-4a3b-9c4d-0e1f2a3b4c01'::uuid, y."Id", v_soft FROM "TicketTypes" y WHERE y."IsDeleted" = FALSE AND y."ProjectId" IS NULL;
                    END IF;
                END $$
                """);

            migrationBuilder.DropTable(
                name: "ProjectTicketTypeFields");

            migrationBuilder.DropTable(
                name: "ProjectTicketTypes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Setup",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketFields_Project",
                table: "TicketFields");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketStatuses_Project",
                table: "TicketStatuses");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketTypes_Project",
                table: "TicketTypes");

            migrationBuilder.DropTable(
                name: "TicketSetupFields");

            migrationBuilder.DropTable(
                name: "TicketSetupTypes");

            migrationBuilder.DropTable(
                name: "TicketSetups");

            migrationBuilder.DropIndex(
                name: "UQ_TicketTypes_ActiveName",
                table: "TicketTypes");

            migrationBuilder.DropIndex(
                name: "UQ_TicketStatuses_ActiveName",
                table: "TicketStatuses");

            migrationBuilder.DropIndex(
                name: "UQ_TicketFields_ActiveName",
                table: "TicketFields");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "TicketTypes");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "TicketStatuses");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "TicketFields");

            migrationBuilder.DropColumn(
                name: "TicketSetupId",
                table: "Projects");

            migrationBuilder.CreateTable(
                name: "ProjectTicketTypes",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketTypes", x => new { x.ProjectId, x.TicketTypeId });
                    table.ForeignKey(
                        name: "FK_ProjTicketTypes_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketTypes_Type",
                        column: x => x.TicketTypeId,
                        principalTable: "TicketTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketTypes_Workflow",
                        column: x => x.TicketWorkflowId,
                        principalTable: "TicketWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketTypeFields",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketFieldId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    IsRequired = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketTypeFields", x => new { x.ProjectId, x.TicketTypeId, x.TicketFieldId });
                    table.ForeignKey(
                        name: "FK_ProjTicketTypeFields_Field",
                        column: x => x.TicketFieldId,
                        principalTable: "TicketFields",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketTypeFields_ProjectType",
                        columns: x => new { x.ProjectId, x.TicketTypeId },
                        principalTable: "ProjectTicketTypes",
                        principalColumns: new[] { "ProjectId", "TicketTypeId" });
                });

            migrationBuilder.CreateIndex(
                name: "UQ_TicketTypes_ActiveName",
                table: "TicketTypes",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketStatuses_ActiveName",
                table: "TicketStatuses",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketFields_ActiveName",
                table: "TicketFields",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");
        }
    }
}
