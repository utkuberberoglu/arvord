using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// A report may be a background process too (2026-11-25, the trade package's "Item history"): CK_TplWorkflows_Kind, which
    /// refused IsReport and IsBackground together, is dropped. Such a report is not in the menu and is opened only from a row button.
    /// Customer data impact: none - only a check is dropped; no row changes, and every existing process keeps its kind.
    /// </summary>
    public partial class ReportsOpenedFromARow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWorkflows_Kind",
                table: "TemplateWorkflows");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWorkflows_Kind",
                table: "TemplateWorkflows",
                sql: "\"IsReport\" = FALSE OR \"IsBackground\" = FALSE");
        }
    }
}
