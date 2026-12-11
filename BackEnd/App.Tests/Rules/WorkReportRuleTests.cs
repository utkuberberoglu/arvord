using App.Application.Features.Projects;

namespace App.Tests.Rules
{
    /// <summary>
    /// What the work reports read from a ticket's history (BackEnd/CLAUDE.md "Ticket tracking", README "To do" 6 C-F): a ticket is
    /// done from the start of its last stretch in a done status, and not done once it left one; its work started when it was
    /// first in a status of work (neither "to do" nor done); its cycle is from that start (or, never started, its opening) to done; it is resolved each time it goes into done from a
    /// status that is not; a removed ticket counts nowhere; weeks are ISO weeks; the median of an even count is the mean of the
    /// two middle ones.
    /// </summary>
    public sealed class WorkReportRuleTests
    {
        private static readonly Guid ToDo = Guid.NewGuid(), Doing = Guid.NewGuid(), Review = Guid.NewGuid(), Done = Guid.NewGuid(), Closed = Guid.NewGuid();
        private static bool IsDone(Guid s) => s == Done || s == Closed;
        private static bool IsToDo(Guid s) => s == ToDo;
        private static readonly DateTime Day1 = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

        private static List<TicketState> States(params (int Days, Guid Status, bool Removed)[] steps) =>
            steps.Select(s => new TicketState(Day1.AddDays(s.Days), null, null, s.Status, s.Removed)).ToList();

        [Fact]
        public void A_ticket_is_done_from_the_start_of_its_last_done_stretch()
        {
            var states = States((0, ToDo, false), (1, Doing, false), (3, Done, false), (4, Doing, false), (6, Done, false), (7, Closed, false));
            Assert.Equal(Day1.AddDays(6), WorkReportRules.DoneAt(states, IsDone));
            Assert.Null(WorkReportRules.DoneAt(States((0, ToDo, false), (2, Done, false), (3, Doing, false)), IsDone));
            Assert.Null(WorkReportRules.DoneAt(States((0, ToDo, false), (2, Done, false), (3, Done, true)), IsDone));
        }

        [Fact]
        public void Its_work_starts_when_it_first_leaves_to_do_and_its_cycle_runs_to_done()
        {
            var states = States((0, ToDo, false), (2, Doing, false), (3, Review, false), (5, Done, false));
            Assert.Equal(Day1.AddDays(2), WorkReportRules.StartedAt(states, IsToDo, IsDone));
            Assert.Equal(3m, WorkReportRules.CycleDays(states, IsDone, IsToDo));
            // Never started: from its opening.
            Assert.Equal(4m, WorkReportRules.CycleDays(States((0, ToDo, false), (4, Done, false)), IsDone, IsToDo));
            Assert.Null(WorkReportRules.CycleDays(States((0, ToDo, false), (1, Doing, false)), IsDone, IsToDo));
        }

        [Fact]
        public void Each_move_into_done_from_a_status_not_done_is_a_resolution()
        {
            var states = States((0, ToDo, false), (1, Done, false), (2, Closed, false), (3, Doing, false), (4, Done, false));
            Assert.Equal([Day1.AddDays(1), Day1.AddDays(4)], WorkReportRules.Resolutions(states, IsDone));
        }

        [Fact]
        public void At_a_days_end_a_ticket_is_its_last_state_of_that_day_and_nothing_before_it_opened_or_once_removed()
        {
            var states = States((0, ToDo, false), (1, Doing, false), (2, Doing, true));
            Assert.Null(WorkReportRules.AtEndOf(states, Day1.AddDays(-1)));
            Assert.Equal(ToDo, WorkReportRules.AtEndOf(states, Day1)!.Status);
            Assert.Equal(Doing, WorkReportRules.AtEndOf(states, Day1.AddDays(1))!.Status);
            Assert.Null(WorkReportRules.AtEndOf(states, Day1.AddDays(2)));
        }

        [Fact]
        public void Weeks_are_iso_weeks_and_the_median_of_an_even_count_is_its_middle_pairs_mean()
        {
            Assert.Equal("2026-W49", WorkReportRules.WeekOf(new DateTime(2026, 12, 1)));
            Assert.Equal("2026-W53", WorkReportRules.WeekOf(new DateTime(2027, 1, 1)));
            Assert.Equal(3m, WorkReportRules.Median([5m, 1m, 3m]));
            Assert.Equal(2.5m, WorkReportRules.Median([4m, 1m, 2m, 3m]));
            Assert.Null(WorkReportRules.Median([]));
            Assert.Equal(3, WorkReportRules.Days(Day1, Day1.AddDays(2)).Count());
        }
    }
}
