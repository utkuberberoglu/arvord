using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_BizCalHolidays_Id"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FirstDay = table.Column<DateOnly>(type: "date", nullable: false),
                    LastDay = table.Column<DateOnly>(type: "date", nullable: false),
                    OffFrom = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: true),
                    EveryYear = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_BizCalHolidays_EveryYear"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_BizCalHolidays_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessCalendarHolidays", x => x.Id);
                    table.CheckConstraint("CK_BizCalHolidays_Days", "[FirstDay] <= [LastDay]");
                });

            migrationBuilder.CreateTable(
                name: "BusinessCalendarHours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_BizCalHours_Id"),
                    Weekday = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_BizCalHours_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessCalendarHours", x => x.Id);
                    table.CheckConstraint("CK_BizCalHours_Range", "[StartTime] < [EndTime] OR [EndTime] = N'00:00:00'");
                    table.CheckConstraint("CK_BizCalHours_Weekday", "[Weekday] IN (N'Monday', N'Tuesday', N'Wednesday', N'Thursday', N'Friday', N'Saturday', N'Sunday')");
                });

            migrationBuilder.CreateTable(
                name: "BusinessCalendars",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_BizCalendars_Id"),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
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
