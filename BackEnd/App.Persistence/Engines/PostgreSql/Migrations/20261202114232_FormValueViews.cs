using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// Form values readable by name (owner's decision 2026-12-02): a process's values stay stored by field GUID
    /// (WorkflowInstances.FormData, a done step's own copy in WorkflowSteps.FieldValues; README decision 8), and three views
    /// show each value with its field's code and label, for whoever looks at the data or writes a report in SQL. Plain views,
    /// read only; the model does not change (no table, column or row). The same rows and the same Value text as the SQL
    /// Server views: the text is read as json, not jsonb - json keeps an object or array as it was stored (jsonb would write
    /// it again, with spaces and its keys reordered), as SQL Server's OPENJSON does - so a string is its text (no quotes,
    /// escapes read), a number as written, true / false, a JSON null NULL, an object or array (a Reference's { id, text }, a
    /// table's rows, files) its JSON text as stored. Value compares as the tables' text does (the "ci" collation). A key
    /// that is no field's Id is left out (pg_input_is_valid: never a failed cast), FormData that is no JSON object gives no
    /// rows; a deleted field's value shows with IsDeleted = true.
    /// A later migration that changes a column these views read (its type, its length, its collation) or drops it drops the
    /// views first and makes them again: PostgreSQL refuses it while a view uses the column.
    /// Customer data impact: none - three new views; nothing stored changes.
    /// </summary>
    public partial class FormValueViews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Each top-level field's value of each process (one row per key of FormData that is a field's Id).
            migrationBuilder.Sql("""
                CREATE VIEW "WorkflowInstanceValues" AS
                SELECT i."Id" AS "WorkflowInstanceId", i."RequestNumber", i."TemplateWorkflowId",
                    f."Id" AS "FieldId", f."Code", f."Label", f."DataType", f."IsDeleted", j.value COLLATE "ci" AS "Value"
                FROM "WorkflowInstances" i
                CROSS JOIN LATERAL json_each_text(CASE WHEN json_typeof(i."FormData"::json) = 'object' THEN i."FormData"::json END) j
                JOIN "TemplateWorkflowFields" f ON f."Id" = CASE WHEN pg_input_is_valid(j.key, 'uuid') THEN j.key::uuid END;
                """);

            // Each done step's own copy: the values of the fields it showed, as they were when it was done.
            migrationBuilder.Sql("""
                CREATE VIEW "WorkflowStepValues" AS
                SELECT s."Id" AS "WorkflowStepId", s."WorkflowInstanceId", i."RequestNumber", i."TemplateWorkflowId",
                    s."TemplateWorkflowStepId", ts."Name" AS "StepName",
                    f."Id" AS "FieldId", f."Code", f."Label", f."DataType", f."IsDeleted", j.value COLLATE "ci" AS "Value"
                FROM "WorkflowSteps" s
                JOIN "WorkflowInstances" i ON i."Id" = s."WorkflowInstanceId"
                JOIN "TemplateWorkflowSteps" ts ON ts."Id" = s."TemplateWorkflowStepId"
                CROSS JOIN LATERAL json_each_text(CASE WHEN json_typeof(s."FieldValues"::json) = 'object' THEN s."FieldValues"::json END) j
                JOIN "TemplateWorkflowFields" f ON f."Id" = CASE WHEN pg_input_is_valid(j.key, 'uuid') THEN j.key::uuid END;
                """);

            // Each cell of a Table field's rows (RowNumber from 1, in the rows' order); the field columns are the cell's column.
            migrationBuilder.Sql("""
                CREATE VIEW "WorkflowInstanceTableValues" AS
                SELECT i."Id" AS "WorkflowInstanceId", i."RequestNumber", i."TemplateWorkflowId",
                    t."Id" AS "TableFieldId", t."Code" AS "TableCode", r.n::integer AS "RowNumber",
                    c."Id" AS "FieldId", c."Code", c."Label", c."DataType", c."IsDeleted", v.value COLLATE "ci" AS "Value"
                FROM "WorkflowInstances" i
                CROSS JOIN LATERAL json_each(CASE WHEN json_typeof(i."FormData"::json) = 'object' THEN i."FormData"::json END) j
                JOIN "TemplateWorkflowFields" t ON t."Id" = CASE WHEN pg_input_is_valid(j.key, 'uuid') THEN j.key::uuid END AND t."DataType" = 'Table'
                CROSS JOIN LATERAL json_array_elements(CASE WHEN json_typeof(j.value) = 'array' THEN j.value END) WITH ORDINALITY r(cells, n)
                CROSS JOIN LATERAL json_each_text(CASE WHEN json_typeof(r.cells) = 'object' THEN r.cells END) v
                JOIN "TemplateWorkflowFields" c ON c."Id" = CASE WHEN pg_input_is_valid(v.key, 'uuid') THEN v.key::uuid END AND c."ParentFieldId" = t."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP VIEW "WorkflowInstanceTableValues";""");
            migrationBuilder.Sql("""DROP VIEW "WorkflowStepValues";""");
            migrationBuilder.Sql("""DROP VIEW "WorkflowInstanceValues";""");
        }
    }
}
