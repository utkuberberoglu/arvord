using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// A field may hold a day and a time (2026-11-28, user request: hourly leave): CK_TplWfFields_DataType takes 'DateTime', a
    /// moment stored in UTC ("yyyy-MM-ddTHH:mm:ssZ") and shown in each person's own clock.
    /// Customer data impact: none - only a value is added to the check; no row changes, and every Date field stays a day.
    /// </summary>
    public partial class FieldDateTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfFields_DataType",
                table: "TemplateWorkflowFields");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfFields_DataType",
                table: "TemplateWorkflowFields",
                sql: "[DataType] IN (N'Text', N'Number', N'Decimal', N'Date', N'DateTime', N'Bool', N'Table', N'Reference', N'Files')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfFields_DataType",
                table: "TemplateWorkflowFields");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfFields_DataType",
                table: "TemplateWorkflowFields",
                sql: "[DataType] IN (N'Text', N'Number', N'Decimal', N'Date', N'Bool', N'Table', N'Reference', N'Files')");
        }
    }
}
