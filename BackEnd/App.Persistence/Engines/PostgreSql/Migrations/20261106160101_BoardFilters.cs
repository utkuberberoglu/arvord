using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// Saved filters and the board's limits (2026-11-06): a project's saved ticket filters (ProjectFilters - a person's own or
    /// shared, or the board's quick filter) and a board column's limit (ProjectBoardColumns.WipLimit, a warning only).
    /// Customer data impact: none - a new, empty table and a new empty column.
    /// </summary>
    public partial class BoardFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WipLimit",
                table: "ProjectBoardColumns",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProjectFilters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    Query = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false, collation: "ci"),
                    IsShared = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectFilters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjFilters_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjFilters_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProjBoardColumns_WipLimit",
                table: "ProjectBoardColumns",
                sql: "\"WipLimit\" IS NULL OR (\"WipLimit\" > 0 AND \"WipLimit\" <= 999)");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjFilters_Name",
                table: "ProjectFilters",
                columns: new[] { "ProjectId", "UserId", "Name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectFilters");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProjBoardColumns_WipLimit",
                table: "ProjectBoardColumns");

            migrationBuilder.DropColumn(
                name: "WipLimit",
                table: "ProjectBoardColumns");
        }
    }
}
