using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Where a status's box sits in its workflow's drawing (owner's decision 2026-12-10: placed by hand, as in Jira).
    /// Customer data impact: none - a new empty table; every workflow is drawn by itself until its boxes are moved.
    /// </summary>
    public partial class TicketWorkflowPlaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TicketWorkflowPlaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_TicketWfPlaces_Id"),
                    TicketWorkflowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketStatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    X = table.Column<int>(type: "int", nullable: false),
                    Y = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_TicketWfPlaces_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketWorkflowPlaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketWfPlaces_Status",
                        column: x => x.TicketStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketWfPlaces_Workflow",
                        column: x => x.TicketWorkflowId,
                        principalTable: "TicketWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfPlaces_Status",
                table: "TicketWorkflowPlaces",
                columns: new[] { "TicketWorkflowId", "TicketStatusId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TicketWorkflowPlaces");
        }
    }
}
