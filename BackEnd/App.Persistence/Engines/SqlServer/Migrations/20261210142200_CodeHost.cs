using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// The code host (owner, 2026-12-10, README "To do" 6 G): which one the company uses and its hooks' secret (protected) on
    /// CompanySettings, the commits, branches and pull / merge requests it tells of (CodeItems) and the tickets they name.
    /// Customer data impact: none - two empty columns and two new empty tables; nothing changes until an administrator chooses a host.
    /// </summary>
    public partial class CodeHost : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CodeHostKind",
                table: "CompanySettings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CodeHostSecret",
                table: "CompanySettings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CodeItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_CodeItems_Id"),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Repository = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Ref = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Author = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    State = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    SourceBranch = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    TargetBranch = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    At = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_CodeItems_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodeItems", x => x.Id);
                    table.CheckConstraint("CK_CodeItems_Kind", "[Kind] IN (N'Commit', N'Branch', N'Request')");
                    table.CheckConstraint("CK_CodeItems_State", "[State] IS NULL OR [State] IN (N'Open', N'Merged', N'Closed')");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketCodeItems",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CodeItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketCodeItems_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketCodeItems", x => new { x.ProjectTicketId, x.CodeItemId });
                    table.ForeignKey(
                        name: "FK_ProjTicketCodeItems_Item",
                        column: x => x.CodeItemId,
                        principalTable: "CodeItems",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketCodeItems_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanySettings_CodeHostKind",
                table: "CompanySettings",
                sql: "[CodeHostKind] IS NULL OR [CodeHostKind] IN (N'GitHub', N'GitLab', N'AzureDevOps')");

            migrationBuilder.CreateIndex(
                name: "UQ_CodeItems_Ref",
                table: "CodeItems",
                columns: new[] { "Kind", "Repository", "Ref" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketCodeItems_Item",
                table: "ProjectTicketCodeItems",
                column: "CodeItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectTicketCodeItems");

            migrationBuilder.DropTable(
                name: "CodeItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanySettings_CodeHostKind",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "CodeHostKind",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "CodeHostSecret",
                table: "CompanySettings");
        }
    }
}
