using App.Application.Features.Calendar;
using App.Application.Features.Engine;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Tests.Rules
{
    /// <summary>
    /// A step's timer (BackEnd/CLAUDE.md "Business calendar" → Timers): it fires when the step has waited its minutes, counted
    /// on the clock (the default, every timer before 2026-11-15) or in the business calendar's working time; one that counts
    /// working time on a calendar without any never fires; a done step, or a timer that could not act, has no time. The
    /// office works Monday to Friday, 09:00-18:00, in Istanbul; 20 November 2026 is a Friday.
    /// </summary>
    public sealed class StepTimerTests
    {
        private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

        private static readonly WorkingTime Office = new(Istanbul,
            new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
                .Select(d => new WorkingRange(d, new TimeOnly(9, 0), new TimeOnly(18, 0))), []);

        private static DateTime At(int year, int month, int day, int hour, int minute = 0) =>
            TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified), Istanbul);

        private static TemplateWorkflowStep Step(int minutes, TimerCounts counts = TimerCounts.Clock) =>
            new() { Timerminutes = minutes, Timeractionid = Guid.NewGuid(), Timercounts = counts };

        private static WorkflowStep OpenedAt(DateTime utc) => new() { Createdat = utc };

        [Fact]
        public void A_timer_counts_the_clock_by_default()
        {
            var step = Step(60);
            Assert.False(StepTimer.NeedsCalendar(step));
            Assert.Equal(At(2026, 11, 20, 18, 30), StepTimer.FiresAt(OpenedAt(At(2026, 11, 20, 17, 30)), step, null));
        }

        [Fact]
        public void A_timer_that_counts_working_time_skips_the_night_and_the_weekend()
        {
            var step = Step(60, TimerCounts.WorkingTime);
            Assert.True(StepTimer.NeedsCalendar(step));
            // Friday 17:30-18:00 (30 min), then Monday 09:00-09:30.
            Assert.Equal(At(2026, 11, 23, 9, 30), StepTimer.FiresAt(OpenedAt(At(2026, 11, 20, 17, 30)), step, Office));
        }

        [Fact]
        public void A_timer_that_counts_working_time_never_fires_on_a_calendar_without_any()
        {
            var none = new WorkingTime(Istanbul, [], []);
            Assert.Null(StepTimer.FiresAt(OpenedAt(At(2026, 11, 20, 10)), Step(60, TimerCounts.WorkingTime), none));
        }

        [Fact]
        public void A_done_step_or_a_timer_that_could_not_act_has_no_time()
        {
            var step = Step(60);
            Assert.Null(StepTimer.FiresAt(new WorkflowStep { Createdat = At(2026, 11, 20, 10), Workflowstepactionid = Guid.NewGuid() }, step, null));
            Assert.Null(StepTimer.FiresAt(new WorkflowStep { Createdat = At(2026, 11, 20, 10), Timerproblem = "The action is not offered." }, step, null));
            Assert.Null(StepTimer.FiresAt(OpenedAt(At(2026, 11, 20, 10)), new TemplateWorkflowStep(), null));
        }
    }
}
