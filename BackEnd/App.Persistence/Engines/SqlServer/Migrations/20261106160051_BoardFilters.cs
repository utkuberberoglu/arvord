using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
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
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProjectFilters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjFilters_Id"),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Query = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsShared = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjFilters_IsShared"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjFilters_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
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
                sql: "[WipLimit] IS NULL OR ([WipLimit] > 0 AND [WipLimit] <= 999)");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjFilters_Name",
                table: "ProjectFilters",
                columns: new[] { "ProjectId", "UserId", "Name" },
                unique: true);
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
