using App.Domain.Entities;
using App.Repositories;
using Microsoft.Extensions.Logging;

namespace App.Persistence.Calendar
{
    /// <summary>
    /// The company's business calendar is made at start when it is missing (user decisions 2026-11-15; BackEnd/CLAUDE.md
    /// "Business calendar"), after the first administrator: its one row in the server's time zone (as an IANA id, UTC when
    /// the server's has none) and a working week of Monday to Friday, 09:00 to 18:00. Nothing counts working time until a
    /// step or a schedule chooses to, so the first week changes nothing; Administration → Business calendar sets the real one.
    /// </summary>
    public static class CompanyCalendar
    {
        private static readonly DayOfWeek[] FirstWorkingDays =
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

        public static void Ensure(AppDbContext db, ILogger logger)
        {
            if (db.BusinessCalendars.Any(c => c.Id == BusinessCalendar.CompanyId))
                return;
            var zone = ServerZone();
            db.BusinessCalendars.Add(new BusinessCalendar { Id = BusinessCalendar.CompanyId, Timezone = zone });
            if (!db.BusinessCalendarHours.Any())
            {
                foreach (var day in FirstWorkingDays)
                    db.BusinessCalendarHours.Add(new BusinessCalendarHour { Id = Guid.NewGuid(), Weekday = day, Starttime = new TimeOnly(9, 0), Endtime = new TimeOnly(18, 0) });
            }
            db.SaveChanges();
            logger.LogInformation("Business calendar: made in the time zone {Zone}, Monday to Friday 09:00-18:00 (Administration → Business calendar changes it).", zone);
        }

        // The server's time zone as an IANA id: Windows names its zones its own way ("Turkey Standard Time").
        private static string ServerZone()
        {
            var local = TimeZoneInfo.Local;
            if (local.HasIanaId)
                return local.Id;
            return TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out var iana) ? iana : "UTC";
        }
    }
}
