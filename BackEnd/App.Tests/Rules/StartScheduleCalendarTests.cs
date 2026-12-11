using App.Application.Features.Calendar;
using App.Application.Features.Engine;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Tests.Rules
{
    /// <summary>
    /// Scheduled starts and the business calendar (BackEnd/CLAUDE.md "Scheduled starts", "Business calendar"): the runs are
    /// on the calendar's clock, not the server's; a run on a day that is not a working day happens as the schedule says - at
    /// its time anyway (the default), at the same time on the next working day (two runs moved onto one day start once), or
    /// not at all. The office works Monday to Friday, 09:00-18:00, in Istanbul; 16 November 2026 is a Monday.
    /// </summary>
    public sealed class StartScheduleCalendarTests
    {
        private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

        private static readonly DayOfWeek[] Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

        private static WorkingTime Office(TimeZoneInfo zone, params HolidayDays[] holidays) =>
            new(zone, Weekdays.Select(d => new WorkingRange(d, new TimeOnly(9, 0), new TimeOnly(18, 0))), holidays);

        private static DateTime At(TimeZoneInfo zone, int year, int month, int day, int hour, int minute = 0) =>
            TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified), zone);

        private static DateTime At(int year, int month, int day, int hour, int minute = 0) => At(Istanbul, year, month, day, hour, minute);

        private static TemplateWorkflowSchedule Schedule(ScheduleRepeat repeat, DateTime firstUtc, OnNonWorkingDay onDayOff = OnNonWorkingDay.Run) =>
            new() { Repeat = repeat, Startsat = firstUtc, Onnonworkingday = onDayOff };

        [Fact]
        public void The_runs_are_on_the_calendars_clock_not_the_servers()
        {
            // Daily at 08:30 in Berlin from Friday 27 March 2026; Berlin moves its clocks on Sunday the 29th.
            var schedule = Schedule(ScheduleRepeat.Daily, At(Berlin, 2026, 3, 27, 8, 30));
            var monday = new DateTime(2026, 3, 30, 12, 0, 0, DateTimeKind.Utc);
            Assert.Equal(At(Berlin, 2026, 3, 30, 8, 30), StartSchedule.LatestDue(schedule, Office(Berlin), monday));       // 06:30 UTC
            Assert.Equal(new DateTime(2026, 3, 30, 7, 30, 0), StartSchedule.LatestDue(schedule, Office(Istanbul), monday)); // no change of clocks there
        }

        [Fact]
        public void A_run_on_a_day_off_happens_at_its_time_by_default()
        {
            var schedule = Schedule(ScheduleRepeat.Daily, At(2026, 11, 16, 8, 30));
            Assert.Equal(At(2026, 11, 21, 8, 30), StartSchedule.LatestDue(schedule, Office(Istanbul), At(2026, 11, 21, 10)));
        }

        [Fact]
        public void A_run_on_a_day_off_can_move_to_the_next_working_day_and_starts_once()
        {
            var calendar = Office(Istanbul);
            var schedule = Schedule(ScheduleRepeat.Daily, At(2026, 11, 16, 8, 30), OnNonWorkingDay.NextWorkday);
            var friday = At(2026, 11, 20, 8, 30);

            // Saturday: Friday's run is the latest; Saturday's and Sunday's wait for Monday.
            Assert.Equal(friday, StartSchedule.LatestDue(schedule, calendar, At(2026, 11, 21, 10)));
            Assert.False(StartSchedule.IsDue(schedule, calendar, friday, At(2026, 11, 22, 10)));
            Assert.Equal(At(2026, 11, 23, 8, 30), StartSchedule.Next(schedule, calendar, friday, At(2026, 11, 22, 10)));

            // Monday: due once for the three runs, then not again.
            Assert.True(StartSchedule.IsDue(schedule, calendar, friday, At(2026, 11, 23, 9)));
            Assert.False(StartSchedule.IsDue(schedule, calendar, At(2026, 11, 23, 8, 30), At(2026, 11, 23, 9)));
        }

        [Fact]
        public void A_run_on_a_holiday_moves_past_it()
        {
            // Monthly on the 29th; 29 October 2026 (a Thursday) is a holiday: that run is on Friday the 30th.
            var calendar = Office(Istanbul, new HolidayDays(new DateOnly(2026, 10, 29), new DateOnly(2026, 10, 29)));
            var schedule = Schedule(ScheduleRepeat.Monthly, At(2026, 9, 29, 10), OnNonWorkingDay.NextWorkday);
            Assert.Equal(At(2026, 10, 30, 10), StartSchedule.Next(schedule, calendar, At(2026, 9, 29, 10), At(2026, 10, 29, 12)));
        }

        [Fact]
        public void A_run_on_a_day_off_can_be_skipped()
        {
            // Weekly on Wednesdays at 09:00; Wednesday 25 November 2026 is a holiday.
            var calendar = Office(Istanbul, new HolidayDays(new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25)));
            var schedule = Schedule(ScheduleRepeat.Weekly, At(2026, 11, 18, 9), OnNonWorkingDay.Skip);
            var thursday = At(2026, 11, 26, 12);
            Assert.Equal(At(2026, 11, 18, 9), StartSchedule.LatestDue(schedule, calendar, thursday));
            Assert.False(StartSchedule.IsDue(schedule, calendar, At(2026, 11, 18, 9), thursday));
            Assert.Equal(At(2026, 12, 2, 9), StartSchedule.Next(schedule, calendar, At(2026, 11, 18, 9), thursday));
        }

        [Fact]
        public void A_single_run_on_a_day_off_that_is_skipped_never_happens()
        {
            var schedule = Schedule(ScheduleRepeat.Once, At(2026, 11, 21, 9), OnNonWorkingDay.Skip);
            Assert.Null(StartSchedule.LatestDue(schedule, Office(Istanbul), At(2026, 11, 22, 9)));
            Assert.Null(StartSchedule.Next(schedule, Office(Istanbul), null, At(2026, 11, 20, 9)));
        }
    }
}
