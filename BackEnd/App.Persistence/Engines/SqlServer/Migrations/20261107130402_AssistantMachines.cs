using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// The assistant's computers (2026-11-07): AssistantMachines - a Windows PC of the customer's that runs the assistant's
    /// model (the Arvord AI app with Ollama) and connects out to the server: its name, its key's SHA-256, the chosen model, the
    /// administrator's switch.
    /// Customer data impact: none (a new table; no existing data changes). The settings Assistant:Enabled and Assistant:Address
    /// are no longer read: the assistant is on while one of these computers is switched on (release notes).
    /// </summary>
    public partial class AssistantMachines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssistantMachines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_AsstMachines_Id"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    KeyHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsOn = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "1")
                        .Annotation("Relational:DefaultConstraintName", "DF_AsstMachines_IsOn"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_AsstMachines_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssistantMachines", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssistantMachines");
        }
    }
}
