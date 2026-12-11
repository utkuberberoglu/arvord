using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// The business calendar's choices (2026-11-15, README To do #5, A3 and A4): TemplateWorkflowSteps.TimerCounts - a step's
    /// timer counts the clock or the calendar's working time -, TemplateWorkflowSchedules.OnNonWorkingDay - a scheduled run on a
    /// day that is not a working day runs anyway, moves to the next working day or is skipped.
    /// Customer data impact: none - every existing timer gets Clock and every existing schedule Run, so they work as before
    /// (a schedule's times are now read on the business calendar's clock, made in the server's time zone).
    /// </summary>
    public partial class TimerCountsAndDayOff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TimerCounts",
                table: "TemplateWorkflowSteps",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: false,
                defaultValueSql: "N'Clock'")
                .Annotation("Relational:DefaultConstraintName", "DF_TplWfSteps_TimerCounts");

            migrationBuilder.AddColumn<string>(
                name: "OnNonWorkingDay",
                table: "TemplateWorkflowSchedules",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: false,
                defaultValueSql: "N'Run'")
                .Annotation("Relational:DefaultConstraintName", "DF_TplWfSchedules_OnNonWorkingDay");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfSteps_TimerCounts",
                table: "TemplateWorkflowSteps",
                sql: "[TimerCounts] IN (N'Clock', N'WorkingTime')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfSchedules_OnNonWorkingDay",
                table: "TemplateWorkflowSchedules",
                sql: "[OnNonWorkingDay] IN (N'Run', N'NextWorkday', N'Skip')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfSteps_TimerCounts",
                table: "TemplateWorkflowSteps");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfSchedules_OnNonWorkingDay",
                table: "TemplateWorkflowSchedules");

            migrationBuilder.DropColumn(
                name: "TimerCounts",
                table: "TemplateWorkflowSteps")
                .Annotation("Relational:DefaultConstraintName", "DF_TplWfSteps_TimerCounts");

            migrationBuilder.DropColumn(
                name: "OnNonWorkingDay",
                table: "TemplateWorkflowSchedules")
                .Annotation("Relational:DefaultConstraintName", "DF_TplWfSchedules_OnNonWorkingDay");
        }
    }
}
