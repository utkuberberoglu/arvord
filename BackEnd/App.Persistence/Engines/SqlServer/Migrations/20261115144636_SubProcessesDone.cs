using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Sub-processes, the parent design's two choices (2026-11-15, README To do #4): TemplateWorkflowSteps.SubProcessesDoneActionId -
    /// the action a step that starts sub-processes takes by itself once they have all finished -, TemplateWorkflowRelations.StartActionId -
    /// the start action a process whose start has several is started with -, and the one Actors row of the new type SubProcesses that
    /// such an action is credited to.
    /// Customer data impact: none - both columns are empty, so every step waits for a person and every sub-process starts as before.
    /// </summary>
    public partial class SubProcessesDone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Actors_Type",
                table: "Actors");

            migrationBuilder.AddColumn<Guid>(
                name: "SubProcessesDoneActionId",
                table: "TemplateWorkflowSteps",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StartActionId",
                table: "TemplateWorkflowRelations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TplWfRelations_StartAction",
                table: "TemplateWorkflowRelations",
                column: "StartActionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Actors_Type",
                table: "Actors",
                sql: "[ActorType] IN (N'User', N'Timer', N'Schedule', N'Assistant', N'SubProcesses')");

            // The one actor a step's action is credited to when it moves on after its sub-processes (Actor.SubProcessesId).
            migrationBuilder.Sql("INSERT INTO \"Actors\" (\"Id\", \"ActorType\") VALUES ('5f3a9c71-2e84-4b6d-a0c5-8d17e4b2f9a6', 'SubProcesses');");

            migrationBuilder.AddForeignKey(
                name: "FK_TplWfRelations_StartAction",
                table: "TemplateWorkflowRelations",
                column: "StartActionId",
                principalTable: "TemplateWorkflowStepActions",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TplWfSteps_DoneAction",
                table: "TemplateWorkflowSteps",
                column: "SubProcessesDoneActionId",
                principalTable: "TemplateWorkflowStepActions",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"Actors\" WHERE \"Id\" = '5f3a9c71-2e84-4b6d-a0c5-8d17e4b2f9a6';");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfRelations_StartAction",
                table: "TemplateWorkflowRelations");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfSteps_DoneAction",
                table: "TemplateWorkflowSteps");

            migrationBuilder.DropIndex(
                name: "IX_TplWfRelations_StartAction",
                table: "TemplateWorkflowRelations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Actors_Type",
                table: "Actors");

            migrationBuilder.DropColumn(
                name: "SubProcessesDoneActionId",
                table: "TemplateWorkflowSteps");

            migrationBuilder.DropColumn(
                name: "StartActionId",
                table: "TemplateWorkflowRelations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Actors_Type",
                table: "Actors",
                sql: "[ActorType] IN (N'User', N'Timer', N'Schedule', N'Assistant')");
        }
    }
}
