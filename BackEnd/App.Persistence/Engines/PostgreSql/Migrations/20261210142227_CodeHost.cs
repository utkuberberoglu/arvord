using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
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
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                collation: "ci");

            migrationBuilder.AddColumn<string>(
                name: "CodeHostSecret",
                table: "CompanySettings",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                collation: "ci");

            migrationBuilder.CreateTable(
                name: "CodeItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci"),
                    Repository = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci"),
                    Ref = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci"),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci"),
                    Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false, collation: "ci"),
                    Author = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci"),
                    State = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci"),
                    SourceBranch = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci"),
                    TargetBranch = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci"),
                    At = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodeItems", x => x.Id);
                    table.CheckConstraint("CK_CodeItems_Kind", "\"Kind\" IN ('Commit', 'Branch', 'Request')");
                    table.CheckConstraint("CK_CodeItems_State", "\"State\" IS NULL OR \"State\" IN ('Open', 'Merged', 'Closed')");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketCodeItems",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    CodeItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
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
                sql: "\"CodeHostKind\" IS NULL OR \"CodeHostKind\" IN ('GitHub', 'GitLab', 'AzureDevOps')");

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
