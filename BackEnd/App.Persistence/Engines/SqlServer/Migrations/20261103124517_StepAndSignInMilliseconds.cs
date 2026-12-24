using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// WorkflowSteps.CreatedAt and SignInEvents.CreatedAt keep milliseconds (datetime2(3)), as AuditLogs does: a process's
    /// rows (a return to a step) and a person's sign-in events (an unlock right after the lockout) are ordered by them, and
    /// two of them can come in the same second (found by the tests, 2026-11-03).
    /// Customer data impact: none - the column only widens, every time already stored keeps its value (whole seconds);
    /// the rows written from now on have milliseconds. The indexes on the columns are made again (EF).
    /// </summary>
    public partial class StepAndSignInMilliseconds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "WorkflowSteps",
                type: "datetime2(3)",
                precision: 3,
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(0)",
                oldPrecision: 0,
                oldDefaultValueSql: "SYSUTCDATETIME()")
                .Annotation("Relational:DefaultConstraintName", "DF_WfSteps_CreatedAt")
                .OldAnnotation("Relational:DefaultConstraintName", "DF_WfSteps_CreatedAt");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "SignInEvents",
                type: "datetime2(3)",
                precision: 3,
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(0)",
                oldPrecision: 0,
                oldDefaultValueSql: "SYSUTCDATETIME()")
                .Annotation("Relational:DefaultConstraintName", "DF_SignInEvents_CreatedAt")
                .OldAnnotation("Relational:DefaultConstraintName", "DF_SignInEvents_CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "WorkflowSteps",
                type: "datetime2(0)",
                precision: 0,
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldPrecision: 3,
                oldDefaultValueSql: "SYSUTCDATETIME()")
                .Annotation("Relational:DefaultConstraintName", "DF_WfSteps_CreatedAt")
                .OldAnnotation("Relational:DefaultConstraintName", "DF_WfSteps_CreatedAt");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "SignInEvents",
                type: "datetime2(0)",
                precision: 0,
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldPrecision: 3,
                oldDefaultValueSql: "SYSUTCDATETIME()")
                .Annotation("Relational:DefaultConstraintName", "DF_SignInEvents_CreatedAt")
                .OldAnnotation("Relational:DefaultConstraintName", "DF_SignInEvents_CreatedAt");
        }
    }
}
