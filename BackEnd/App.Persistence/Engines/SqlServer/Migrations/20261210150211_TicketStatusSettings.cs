using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// A status's settings (owner, 2026-12-10): passive - no ticket moves into it any more - and who hears a ticket moved into it
    /// (its own Assignments list).
    /// Customer data impact: none - every status stays active (IsPassive 0) and has no list of its own; nothing changes until an
    /// administrator sets them.
    /// </summary>
    public partial class TicketStatusSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPassive",
                table: "TicketStatuses",
                type: "bit",
                nullable: false,
                defaultValueSql: "0")
                .Annotation("Relational:DefaultConstraintName", "DF_TicketStatuses_IsPassive");

            migrationBuilder.AddColumn<Guid>(
                name: "NotifyAssignmentId",
                table: "TicketStatuses",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketStatuses_NotifyList",
                table: "TicketStatuses",
                column: "NotifyAssignmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketStatuses_NotifyList",
                table: "TicketStatuses",
                column: "NotifyAssignmentId",
                principalTable: "Assignments",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TicketStatuses_NotifyList",
                table: "TicketStatuses");

            migrationBuilder.DropIndex(
                name: "IX_TicketStatuses_NotifyList",
                table: "TicketStatuses");

            migrationBuilder.DropColumn(
                name: "IsPassive",
                table: "TicketStatuses")
                .Annotation("Relational:DefaultConstraintName", "DF_TicketStatuses_IsPassive");

            migrationBuilder.DropColumn(
                name: "NotifyAssignmentId",
                table: "TicketStatuses");
        }
    }
}
