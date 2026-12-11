using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Project templates and features (2026-11-06, the work tracker at full parity, P1a): a new project starts from a
    /// template (Scrum, Kanban, Bug tracking; Task tracking, Project management - data the administration changes) and
    /// turns features on (Backlog, Sprints, Estimation; a project with sprints works in Scrum, one without in Kanban);
    /// a project gets a description, a category, a colour, and can be archived.
    /// Customer data impact: every project keeps working as it did (the backlog, sprints and story points on); a company
    /// workflow "Simple workflow" is added unless one of that name exists; the five templates are added.
    /// </summary>
    public partial class ProjectTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Projects",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Projects",
                type: "bit",
                nullable: false,
                defaultValueSql: "0")
                .Annotation("Relational:DefaultConstraintName", "DF_Projects_IsArchived");

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectCategoryId",
                table: "Projects",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tone",
                table: "Projects",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProjectCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjCategories_Id"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjCategories_IsDeleted"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjCategories_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProjectFeatures",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Feature = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjFeatures_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectFeatures", x => new { x.ProjectId, x.Feature });
                    table.CheckConstraint("CK_ProjFeatures_Feature", "[Feature] IN (N'Backlog', N'Sprints', N'Estimation')");
                    table.ForeignKey(
                        name: "FK_ProjFeatures_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTemplates_Id"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Family = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    TicketWorkflowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTemplates_SortOrder"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTemplates_IsDeleted"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTemplates_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTemplates", x => x.Id);
                    table.CheckConstraint("CK_ProjTemplates_Family", "[Family] IN (N'Software', N'Business')");
                    table.ForeignKey(
                        name: "FK_ProjTemplates_Workflow",
                        column: x => x.TicketWorkflowId,
                        principalTable: "TicketWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTemplateFeatures",
                columns: table => new
                {
                    ProjectTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Feature = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTemplateFeatures_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTemplateFeatures", x => new { x.ProjectTemplateId, x.Feature });
                    table.CheckConstraint("CK_ProjTemplateFeatures_Feature", "[Feature] IN (N'Backlog', N'Sprints', N'Estimation')");
                    table.ForeignKey(
                        name: "FK_ProjTemplateFeatures_Template",
                        column: x => x.ProjectTemplateId,
                        principalTable: "ProjectTemplates",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTemplateTypes",
                columns: table => new
                {
                    ProjectTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTemplateTypes_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTemplateTypes", x => new { x.ProjectTemplateId, x.TicketTypeId });
                    table.ForeignKey(
                        name: "FK_ProjTemplateTypes_Template",
                        column: x => x.ProjectTemplateId,
                        principalTable: "ProjectTemplates",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTemplateTypes_Type",
                        column: x => x.TicketTypeId,
                        principalTable: "TicketTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Projects_Tone",
                table: "Projects",
                sql: "[Tone] IS NULL OR [Tone] IN (N'blue', N'amber', N'violet', N'green', N'magenta', N'teal', N'indigo', N'sky')");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjCategories_ActiveName",
                table: "ProjectCategories",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjTemplates_ActiveName",
                table: "ProjectTemplates",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Category",
                table: "Projects",
                column: "ProjectCategoryId",
                principalTable: "ProjectCategories",
                principalColumn: "Id");

            // Every project there is keeps working as it did: the backlog, sprints and story points on.
            migrationBuilder.Sql("""
                INSERT INTO "ProjectFeatures" ("ProjectId", "Feature")
                SELECT p."Id", f."Feature" FROM "Projects" p CROSS JOIN (VALUES ('Backlog'), ('Sprints'), ('Estimation')) AS f ("Feature")
                """);

            // The templates the product starts with (the administration changes them) and the business ones' workflow. The
            // company's workflow and statuses are found by their names (an older database has ids of its own): the
            // "Software workflow" (else the first company workflow), and a status of each category (To Do, In Progress, Done
            // first) for the "Simple workflow" - unless the company has a workflow of that name.
            migrationBuilder.Sql("""
                DECLARE @soft UNIQUEIDENTIFIER = (SELECT TOP (1) "Id" FROM "TicketWorkflows" WHERE "ProjectId" IS NULL AND "IsDeleted" = 0
                    ORDER BY CASE WHEN "Name" = 'Software workflow' THEN 0 ELSE 1 END, "Name");
                DECLARE @todo UNIQUEIDENTIFIER = (SELECT TOP (1) "Id" FROM "TicketStatuses" WHERE "IsDeleted" = 0 AND "Category" = 'ToDo'
                    ORDER BY CASE WHEN "Name" = 'To Do' THEN 0 ELSE 1 END, "Name");
                DECLARE @progress UNIQUEIDENTIFIER = (SELECT TOP (1) "Id" FROM "TicketStatuses" WHERE "IsDeleted" = 0 AND "Category" = 'InProgress'
                    ORDER BY CASE WHEN "Name" = 'In Progress' THEN 0 ELSE 1 END, "Name");
                DECLARE @done UNIQUEIDENTIFIER = (SELECT TOP (1) "Id" FROM "TicketStatuses" WHERE "IsDeleted" = 0 AND "Category" = 'Done'
                    ORDER BY CASE WHEN "Name" = 'Done' THEN 0 ELSE 1 END, "Name");
                DECLARE @simple UNIQUEIDENTIFIER = '4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f11';
                IF @todo IS NOT NULL AND @progress IS NOT NULL AND @done IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM "TicketWorkflows" WHERE "Name" = 'Simple workflow' AND "ProjectId" IS NULL AND "IsDeleted" = 0)
                BEGIN
                    INSERT INTO "TicketWorkflows" ("Id", "Name", "InitialStatusId") VALUES (@simple, 'Simple workflow', @todo);
                    INSERT INTO "TicketWorkflowTransitions" ("TicketWorkflowId", "Name", "FromStatusId", "ToStatusId")
                        SELECT @simple, s."Name", NULL, s."Id" FROM "TicketStatuses" s WHERE s."Id" IN (@todo, @progress, @done);
                END
                ELSE
                    SET @simple = COALESCE((SELECT TOP (1) "Id" FROM "TicketWorkflows" WHERE "Name" = 'Simple workflow' AND "ProjectId" IS NULL
                        AND "IsDeleted" = 0), @soft);
                IF @soft IS NOT NULL
                BEGIN
                    INSERT INTO "ProjectTemplates" ("Id", "Name", "Description", "Family", "TicketWorkflowId", "SortOrder") VALUES
                        ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b01', 'Scrum', 'Plan the work in sprints: a backlog, sprints and story points.', 'Software', @soft, 1),
                        ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b02', 'Kanban', 'Work flows across the board, without sprints.', 'Software', @soft, 2),
                        ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b03', 'Bug tracking', 'Report, sort and fix bugs, ordered in a backlog.', 'Software', @soft, 3),
                        ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b04', 'Task tracking', 'Simple tasks on a board, from To Do to Done.', 'Business', @simple, 1),
                        ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b05', 'Project management', 'Larger pieces of work and their tasks, ordered in a backlog.', 'Business', @simple, 2);
                    INSERT INTO "ProjectTemplateTypes" ("ProjectTemplateId", "TicketTypeId")
                        SELECT t."Id", y."Id" FROM "ProjectTemplates" t JOIN "TicketTypes" y ON y."IsDeleted" = 0 AND (
                               t."Id" IN ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b01', '5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b02')
                            OR (t."Id" = '5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b03' AND y."Name" IN ('Bug', 'Task', 'Sub-task'))
                            OR (t."Id" = '5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b04' AND y."Name" IN ('Task', 'Sub-task'))
                            OR (t."Id" = '5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b05' AND y."Name" IN ('Epic', 'Task', 'Sub-task')));
                    INSERT INTO "ProjectTemplateFeatures" ("ProjectTemplateId", "Feature") VALUES ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b01', 'Backlog'), ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b01', 'Sprints'), ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b01', 'Estimation'), ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b03', 'Backlog'), ('5a7c3b20-6d1e-4f2a-8b3c-9d0e1f2a3b05', 'Backlog');
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Category",
                table: "Projects");

            migrationBuilder.DropTable(
                name: "ProjectCategories");

            migrationBuilder.DropTable(
                name: "ProjectFeatures");

            migrationBuilder.DropTable(
                name: "ProjectTemplateFeatures");

            migrationBuilder.DropTable(
                name: "ProjectTemplateTypes");

            migrationBuilder.DropTable(
                name: "ProjectTemplates");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Projects_Tone",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Projects")
                .Annotation("Relational:DefaultConstraintName", "DF_Projects_IsArchived");

            migrationBuilder.DropColumn(
                name: "ProjectCategoryId",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Tone",
                table: "Projects");
        }
    }
}
