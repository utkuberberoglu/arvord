using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// A ticket's former keys (2026-11-06, the work tracking plan's P3): a ticket moved to another project keeps the key it had
    /// (ProjectTicketFormerKeys), which still opens it, and its number is never given again there.
    /// Customer data impact: none - a new, empty table.
    /// </summary>
    public partial class TicketFormerKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProjectTicketFormerKeys",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    ProjectTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketFormerKeys_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketFormerKeys", x => new { x.ProjectId, x.Number });
                    table.CheckConstraint("CK_ProjTicketFormerKeys_Number", "[Number] > 0");
                    table.ForeignKey(
                        name: "FK_ProjTicketFormerKeys_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketFormerKeys_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketFormerKeys_Ticket",
                table: "ProjectTicketFormerKeys",
                column: "ProjectTicketId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectTicketFormerKeys");
        }
    }
}
