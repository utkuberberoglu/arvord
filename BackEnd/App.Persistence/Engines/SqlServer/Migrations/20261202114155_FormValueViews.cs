using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Form values readable by name (owner's decision 2026-12-02): a process's values stay stored by field GUID
    /// (WorkflowInstances.FormData, a done step's own copy in WorkflowSteps.FieldValues; README decision 8), and three views
    /// show each value with its field's code and label, for whoever looks at the data or writes a report in SQL. Plain views,
    /// read only; the model does not change (no table, column or row). The same rows and the same Value text as the
    /// PostgreSQL views: a string as its text (no quotes, escapes read), a number as written, true / false, a JSON null as
    /// NULL, an object or array (a Reference's { id, text }, a table's rows, files) as its JSON text as stored. A key that
    /// is no field's Id is left out; a deleted field's value shows with IsDeleted = 1. OPENJSON needs compatibility level
    /// 130 (RemoveConditionSteps used it already).
    /// A later migration that changes a column these views read (its type, its length) or drops it drops the views first and
    /// makes them again: here such a view would keep the old column's type or fail when read, and PostgreSQL refuses the
    /// change while a view uses the column.
    /// Customer data impact: none - three new views; nothing stored changes.
    /// </summary>
    public partial class FormValueViews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Each top-level field's value of each process (one row per key of FormData that is a field's Id).
            migrationBuilder.Sql("""
                CREATE VIEW WorkflowInstanceValues AS
                SELECT i.Id AS WorkflowInstanceId, i.RequestNumber, i.TemplateWorkflowId,
                    f.Id AS FieldId, f.Code, f.Label, f.DataType, f.IsDeleted, j.[value] AS [Value]
                FROM WorkflowInstances i
                CROSS APPLY OPENJSON(i.FormData) j
                JOIN TemplateWorkflowFields f ON f.Id = TRY_CONVERT(uniqueidentifier, j.[key]);
                """);

            // Each done step's own copy: the values of the fields it showed, as they were when it was done.
            migrationBuilder.Sql("""
                CREATE VIEW WorkflowStepValues AS
                SELECT s.Id AS WorkflowStepId, s.WorkflowInstanceId, i.RequestNumber, i.TemplateWorkflowId,
                    s.TemplateWorkflowStepId, ts.Name AS StepName,
                    f.Id AS FieldId, f.Code, f.Label, f.DataType, f.IsDeleted, j.[value] AS [Value]
                FROM WorkflowSteps s
                JOIN WorkflowInstances i ON i.Id = s.WorkflowInstanceId
                JOIN TemplateWorkflowSteps ts ON ts.Id = s.TemplateWorkflowStepId
                CROSS APPLY OPENJSON(s.FieldValues) j
                JOIN TemplateWorkflowFields f ON f.Id = TRY_CONVERT(uniqueidentifier, j.[key]);
                """);

            // Each cell of a Table field's rows (RowNumber from 1, in the rows' order); the field columns are the cell's column.
            migrationBuilder.Sql("""
                CREATE VIEW WorkflowInstanceTableValues AS
                SELECT i.Id AS WorkflowInstanceId, i.RequestNumber, i.TemplateWorkflowId,
                    t.Id AS TableFieldId, t.Code AS TableCode, CONVERT(int, r.[key]) + 1 AS RowNumber,
                    c.Id AS FieldId, c.Code, c.Label, c.DataType, c.IsDeleted, v.[value] AS [Value]
                FROM WorkflowInstances i
                CROSS APPLY OPENJSON(i.FormData) j
                JOIN TemplateWorkflowFields t ON t.Id = TRY_CONVERT(uniqueidentifier, j.[key]) AND t.DataType = N'Table'
                CROSS APPLY OPENJSON(CASE WHEN j.[type] = 4 THEN j.[value] END) r
                CROSS APPLY OPENJSON(CASE WHEN r.[type] = 5 THEN r.[value] END) v
                JOIN TemplateWorkflowFields c ON c.Id = TRY_CONVERT(uniqueidentifier, v.[key]) AND c.ParentFieldId = t.Id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW WorkflowInstanceTableValues;");
            migrationBuilder.Sql("DROP VIEW WorkflowStepValues;");
            migrationBuilder.Sql("DROP VIEW WorkflowInstanceValues;");
        }
    }
}
