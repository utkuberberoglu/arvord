using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Who may take a ticket move (owner's decision 2026-12-10): TicketWorkflowTransitions.AssignmentId, the move's own list.
    /// Customer data impact: none - a new empty column; a move without a list is taken as before (by whoever may move tickets).
    /// </summary>
    public partial class TicketMoveWho : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignmentId",
                table: "TicketWorkflowTransitions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TicketWfTransitions_Assignment",
                table: "TicketWorkflowTransitions",
                column: "AssignmentId",
                principalTable: "Assignments",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TicketWfTransitions_Assignment",
                table: "TicketWorkflowTransitions");

            migrationBuilder.DropColumn(
                name: "AssignmentId",
                table: "TicketWorkflowTransitions");
        }
    }
}
