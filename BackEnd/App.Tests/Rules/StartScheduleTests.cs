using App.Application.Features.Calendar;
using App.Application.Features.Engine;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Tests.Rules
{
    /// <summary>
    /// Scheduled starts (BackEnd/CLAUDE.md "Scheduled starts"): the first run, then every day / week / month at that time on
    /// the business calendar's clock; runs missed while the server was down do not pile up - a due schedule starts once; a
    /// stopped one (a problem written) is never due; a monthly one on a day a shorter month lacks runs on that month's last
    /// day. Here the calendar is in the server's time zone and the times are compared on the wall clock, so the tests hold
    /// in any time zone; the calendar's own rules are StartScheduleCalendarTests'.
    /// </summary>
    public sealed class StartScheduleTests
    {
        // A calendar on the server's clock; its days off do not matter here (a schedule runs on them by default).
        private static readonly WorkingTime Server = new(TimeZoneInfo.Local, [], []);

        private static DateTime LocalToUtc(int year, int month, int day, int hour, int minute = 0) =>
            DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified), TimeZoneInfo.Local), DateTimeKind.Utc);

        private static DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.Local);

        private static TemplateWorkflowSchedule Schedule(ScheduleRepeat repeat, DateTime firstUtc, string? problem = null) =>
            new() { Repeat = repeat, Startsat = firstUtc, Problem = problem };

        [Fact]
        public void A_single_start_is_not_due_before_its_time()
        {
            var first = LocalToUtc(2026, 11, 10, 9);
            var schedule = Schedule(ScheduleRepeat.Once, first);
            var before = first.AddMinutes(-1);
            Assert.Null(StartSchedule.LatestDue(schedule, Server, before));
            Assert.False(StartSchedule.IsDue(schedule, Server, null, before));
            Assert.Equal(first, StartSchedule.Next(schedule, Server, null, before));
        }

        [Fact]
        public void A_single_start_is_due_once_and_then_done()
        {
            var first = LocalToUtc(2026, 11, 10, 9);
            var schedule = Schedule(ScheduleRepeat.Once, first);
            var later = first.AddHours(5);
            Assert.True(StartSchedule.IsDue(schedule, Server, null, later));
            Assert.False(StartSchedule.IsDue(schedule, Server, first.AddMinutes(1), later));
            Assert.Null(StartSchedule.Next(schedule, Server, first.AddMinutes(1), later));
        }

        [Fact]
        public void Daily_runs_missed_while_the_server_was_down_start_once()
        {
            var first = LocalToUtc(2026, 11, 1, 8, 30);
            var schedule = Schedule(ScheduleRepeat.Daily, first);
            var now = LocalToUtc(2026, 11, 6, 14, 0);
            var due = StartSchedule.LatestDue(schedule, Server, now);
            Assert.Equal(new DateTime(2026, 11, 6, 8, 30, 0), Local(due!.Value));
            Assert.True(StartSchedule.IsDue(schedule, Server, first, now));         // last ran on the 1st: due, once
            Assert.False(StartSchedule.IsDue(schedule, Server, due.Value, now));    // started for today's run: not again
            Assert.Equal(new DateTime(2026, 11, 7, 8, 30, 0), Local(StartSchedule.Next(schedule, Server, due.Value, now)!.Value));
        }

        [Fact]
        public void Weekly_runs_on_the_same_weekday_and_time()
        {
            var first = LocalToUtc(2026, 11, 2, 9);                         // a Monday
            var schedule = Schedule(ScheduleRepeat.Weekly, first);
            var due = StartSchedule.LatestDue(schedule, Server, LocalToUtc(2026, 11, 20, 10));
            Assert.Equal(new DateTime(2026, 11, 16, 9, 0, 0), Local(due!.Value));
        }

        [Fact]
        public void Monthly_on_the_31st_runs_on_the_last_day_of_a_shorter_month_and_on_the_31st_again_after()
        {
            var schedule = Schedule(ScheduleRepeat.Monthly, LocalToUtc(2027, 1, 31, 12));
            Assert.Equal(new DateTime(2027, 2, 28, 12, 0, 0), Local(StartSchedule.LatestDue(schedule, Server, LocalToUtc(2027, 2, 28, 13))!.Value));
            Assert.Equal(new DateTime(2027, 3, 31, 12, 0, 0), Local(StartSchedule.LatestDue(schedule, Server, LocalToUtc(2027, 3, 31, 13))!.Value));
        }

        [Fact]
        public void A_stopped_schedule_is_never_due()
        {
            var first = LocalToUtc(2026, 11, 1, 8);
            var schedule = Schedule(ScheduleRepeat.Daily, first, problem: "The start step has no action.");
            Assert.False(StartSchedule.IsDue(schedule, Server, null, first.AddDays(3)));
        }

        [Fact]
        public void The_next_run_is_now_when_it_is_due()
        {
            var first = LocalToUtc(2026, 11, 1, 8);
            var schedule = Schedule(ScheduleRepeat.Daily, first);
            var now = LocalToUtc(2026, 11, 3, 12);
            Assert.Equal(StartSchedule.LatestDue(schedule, Server, now), StartSchedule.Next(schedule, Server, null, now));
        }

        [Fact]
        public void A_schedule_acts_as_schedule_and_nobody_in_the_organization()
        {
            var id = Guid.NewGuid();
            var person = StartSchedule.Person(id);
            Assert.Equal(id, person.Id);
            Assert.Equal("Schedule", person.Name);
        }
    }
}
