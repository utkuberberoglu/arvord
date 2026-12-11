using App.Application.Features.Calendar;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// A scheduled start's rules (user decision 2026-10-07), the one place for them: when it runs - its first run
    /// (StartsAt) then every day / week / month at that time on the business calendar's clock (its time zone, 2026-11-15;
    /// the server's before) - whether it is due, and what process code sees as the one who acts. A run on a day that is not
    /// a working day in the calendar happens as the schedule says (OnNonWorkingDay): at its time anyway (Run, the default),
    /// at the same time on the next working day (NextWorkday), or not at all (Skip). When it last ran is not stored: it is
    /// its actor's last action (the caller reads it). Runs missed while the server was down do not pile up: a due schedule
    /// starts once - two runs moved onto the same working day start once too.
    /// </summary>
    public static class StartSchedule
    {
        // How many runs around now are looked at: a run moved to the next working day can come after runs that follow it
        // would have (a long holiday), and a skipped one is passed over.
        private const int Window = 62;

        // How far ahead the next working day is looked for: a calendar without one in a year has none.
        private const int SearchDays = 366;

        /// <summary>Its latest run at or before now (UTC); null when none has come yet.</summary>
        public static DateTime? LatestDue(TemplateWorkflowSchedule schedule, WorkingTime calendar, DateTime nowUtc)
        {
            var last = LastAtOrBefore(schedule, calendar, nowUtc);
            for (var k = last; k >= 0 && k >= last - Window; k--)
                if (RunOf(schedule, calendar, k) is DateTime at && at <= nowUtc)
                    return at;
            return null;
        }

        /// <summary>Due: not stopped by a problem, and its latest run has not happened yet (lastRun: its last start, UTC).</summary>
        public static bool IsDue(TemplateWorkflowSchedule schedule, WorkingTime calendar, DateTime? lastRun, DateTime nowUtc) =>
            schedule.Problem is null && LatestDue(schedule, calendar, nowUtc) is DateTime due && (lastRun is null || Utc(lastRun.Value) < due);

        /// <summary>Its next run (UTC): now's when it is due, else the first one after now; null when none is left.</summary>
        public static DateTime? Next(TemplateWorkflowSchedule schedule, WorkingTime calendar, DateTime? lastRun, DateTime nowUtc)
        {
            if (IsDue(schedule, calendar, lastRun, nowUtc))
                return LatestDue(schedule, calendar, nowUtc);
            var last = LastAtOrBefore(schedule, calendar, nowUtc);
            var to = schedule.Repeat == ScheduleRepeat.Once ? 0 : last + Window;
            DateTime? next = null;
            for (var k = Math.Max(0, last - Window); k <= to; k++)
                if (RunOf(schedule, calendar, k) is DateTime at && at > nowUtc && (next is null || at < next))
                    next = at;
            return next;
        }

        /// <summary>
        /// A schedule as process code sees who acts (IFlowContext.Actor): named "Schedule", with the schedule's actor Id;
        /// nobody in the organization. The process's initiator is the person it starts on behalf of.
        /// </summary>
        public static App.Sdk.PersonInfo Person(Guid scheduleId) => new(scheduleId, "Schedule", string.Empty, null, null, null, null);

        // The last run whose own time (before a day off moves it) is at or before now; -1 when the first is still ahead.
        private static int LastAtOrBefore(TemplateWorkflowSchedule schedule, WorkingTime calendar, DateTime nowUtc)
        {
            if (Occurrence(schedule, calendar, 0) > nowUtc)
                return -1;
            if (schedule.Repeat == ScheduleRepeat.Once)
                return 0;
            var k = Estimate(schedule, nowUtc);
            while (k > 0 && Occurrence(schedule, calendar, k) > nowUtc)
                k--;
            while (Occurrence(schedule, calendar, k + 1) <= nowUtc)
                k++;
            return k;
        }

        // When the k-th run happens: its own time on a working day; on a day that is not one, as the schedule says.
        private static DateTime? RunOf(TemplateWorkflowSchedule schedule, WorkingTime calendar, int k)
        {
            var at = Occurrence(schedule, calendar, k);
            if (schedule.Onnonworkingday == OnNonWorkingDay.Run)
                return at;
            var local = TimeZoneInfo.ConvertTimeFromUtc(at, calendar.TimeZone);
            var day = DateOnly.FromDateTime(local);
            if (calendar.IsWorkingDay(day))
                return at;
            if (schedule.Onnonworkingday == OnNonWorkingDay.Skip)
                return null;
            for (var i = 1; i <= SearchDays; i++)
                if (calendar.IsWorkingDay(day.AddDays(i)))
                    return calendar.WallToUtc(day.AddDays(i).ToDateTime(TimeOnly.FromDateTime(local)));
            return null;
        }

        // The k-th run (0 = the first) by its own time: the first run's wall-clock time on the calendar's clock, moved by
        // days, weeks or months, back in UTC.
        private static DateTime Occurrence(TemplateWorkflowSchedule schedule, WorkingTime calendar, int k)
        {
            var zone = calendar.TimeZone;
            var local = TimeZoneInfo.ConvertTimeFromUtc(Utc(schedule.Startsat), zone);
            var at = schedule.Repeat switch
            {
                ScheduleRepeat.Daily => local.AddDays(k),
                ScheduleRepeat.Weekly => local.AddDays(7 * k),
                ScheduleRepeat.Monthly => local.AddMonths(k), // a shorter month: its last day
                _ => local
            };
            at = DateTime.SpecifyKind(at, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(at))
                at = at.AddHours(1); // a clock change skipped that hour
            return TimeZoneInfo.ConvertTimeToUtc(at, zone);
        }

        // About how many runs fit between the first one and now (corrected by the callers).
        private static int Estimate(TemplateWorkflowSchedule schedule, DateTime nowUtc)
        {
            var first = Utc(schedule.Startsat);
            var days = (nowUtc - first).TotalDays;
            return Math.Max(0, schedule.Repeat switch
            {
                ScheduleRepeat.Daily => (int)days,
                ScheduleRepeat.Weekly => (int)(days / 7),
                ScheduleRepeat.Monthly => (nowUtc.Year - first.Year) * 12 + nowUtc.Month - first.Month,
                _ => 0
            });
        }

        // Stored as UTC; read back as Unspecified.
        private static DateTime Utc(DateTime value) => value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
