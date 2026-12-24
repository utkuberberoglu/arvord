using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <summary>
    /// The business calendar (2026-11-15, README To do #5): the company's one calendar - BusinessCalendars (its one row, the
    /// time zone as an IANA id), BusinessCalendarHours (the working week's ranges; 00:00 as an end is midnight) and
    /// BusinessCalendarHolidays (an eve: off from OffFrom on its first day; EveryYear). No keys between them: there is one
    /// calendar. The API makes its row at start (CompanyCalendar.Ensure).
    /// Customer data impact: none (three new tables; no existing data changes; nothing counts working time yet).
    /// </summary>
    public partial class BusinessCalendar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessCalendarHolidays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    FirstDay = table.Column<DateOnly>(type: "date", nullable: false),
                    LastDay = table.Column<DateOnly>(type: "date", nullable: false),
                    OffFrom = table.Column<TimeOnly>(type: "time(0) without time zone", precision: 0, nullable: true),
                    EveryYear = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessCalendarHolidays", x => x.Id);
                    table.CheckConstraint("CK_BizCalHolidays_Days", "\"FirstDay\" <= \"LastDay\"");
                });

            migrationBuilder.CreateTable(
                name: "BusinessCalendarHours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Weekday = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false, collation: "ci"),
                    StartTime = table.Column<TimeOnly>(type: "time(0) without time zone", precision: 0, nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time(0) without time zone", precision: 0, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessCalendarHours", x => x.Id);
                    table.CheckConstraint("CK_BizCalHours_Range", "\"StartTime\" < \"EndTime\" OR \"EndTime\" = '00:00:00'");
                    table.CheckConstraint("CK_BizCalHours_Weekday", "\"Weekday\" IN ('Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday')");
                });

            migrationBuilder.CreateTable(
                name: "BusinessCalendars",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TimeZone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "ci"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessCalendars", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessCalendarHolidays");

            migrationBuilder.DropTable(
                name: "BusinessCalendarHours");

            migrationBuilder.DropTable(
                name: "BusinessCalendars");
        }
    }
}
