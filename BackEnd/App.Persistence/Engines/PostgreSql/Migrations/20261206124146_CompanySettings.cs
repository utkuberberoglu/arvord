using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// The company's settings (2026-12-06): CompanySettings, its one row - the language every screen shows ("en", "tr"; a new language
    /// changes the check). The API makes its row at start (CompanySettingsSetup.Ensure), in English. Customer data impact: none - a new
    /// table; the screens stay in English until an administrator chooses another language.
    /// </summary>
    public partial class CompanySettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompanySettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValueSql: "'en'", collation: "ci"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanySettings", x => x.Id);
                    table.CheckConstraint("CK_CompanySettings_Language", "\"Language\" IN ('en', 'tr')");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanySettings");
        }
    }
}
