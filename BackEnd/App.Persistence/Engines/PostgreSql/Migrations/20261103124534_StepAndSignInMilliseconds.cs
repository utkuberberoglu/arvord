using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// WorkflowSteps.CreatedAt and SignInEvents.CreatedAt keep milliseconds (timestamp(3)), as AuditLogs does: a process's
    /// rows (a return to a step) and a person's sign-in events (an unlock right after the lockout) are ordered by them, and
    /// two of them can come in the same second (found by the tests, 2026-11-03).
    /// Customer data impact: none - the column only widens, every time already stored keeps its value (whole seconds);
    /// the rows written from now on have milliseconds.
    /// </summary>
    public partial class StepAndSignInMilliseconds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "WorkflowSteps",
                type: "timestamp(3) without time zone",
                precision: 3,
                nullable: false,
                defaultValueSql: "(now() AT TIME ZONE 'utc')",
                oldClrType: typeof(DateTime),
                oldType: "timestamp(0) without time zone",
                oldPrecision: 0,
                oldDefaultValueSql: "(now() AT TIME ZONE 'utc')");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "SignInEvents",
                type: "timestamp(3) without time zone",
                precision: 3,
                nullable: false,
                defaultValueSql: "(now() AT TIME ZONE 'utc')",
                oldClrType: typeof(DateTime),
                oldType: "timestamp(0) without time zone",
                oldPrecision: 0,
                oldDefaultValueSql: "(now() AT TIME ZONE 'utc')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "WorkflowSteps",
                type: "timestamp(0) without time zone",
                precision: 0,
                nullable: false,
                defaultValueSql: "(now() AT TIME ZONE 'utc')",
                oldClrType: typeof(DateTime),
                oldType: "timestamp(3) without time zone",
                oldPrecision: 3,
                oldDefaultValueSql: "(now() AT TIME ZONE 'utc')");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "SignInEvents",
                type: "timestamp(0) without time zone",
                precision: 0,
                nullable: false,
                defaultValueSql: "(now() AT TIME ZONE 'utc')",
                oldClrType: typeof(DateTime),
                oldType: "timestamp(3) without time zone",
                oldPrecision: 3,
                oldDefaultValueSql: "(now() AT TIME ZONE 'utc')");
        }
    }
}
