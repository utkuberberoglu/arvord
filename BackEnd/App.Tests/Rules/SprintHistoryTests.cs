using App.Application.Features.Projects;

namespace App.Tests.Rules
{
    /// <summary>
    /// A sprint's numbers from the tickets' history (2026-11-06; BackEnd/CLAUDE.md "Ticket tracking"): the history keeps only
    /// a changed column's old value, so a ticket is walked back from now and is, at any moment, what its last change before
    /// it left; a ticket added after the start raises the points still open from that day, one finished or taken out lowers
    /// them; velocity's committed is the points in the sprint when it started, its completed the done points when it closed.
    /// </summary>
    public sealed class SprintHistoryTests
    {
        private static readonly Guid Sprint = Guid.Parse("10000000-0000-0000-0000-000000000001");
        private static readonly Guid Open = Guid.Parse("20000000-0000-0000-0000-000000000001");
        private static readonly Guid Done = Guid.Parse("20000000-0000-0000-0000-000000000002");
        private static readonly DateTime Day1 = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);
        private static bool IsDone(Guid status) => status == Done;

        private static TicketChangeRecord Change(int number, DateTime at, Guid? leftStatus = null, params (string Column, string? Old)[] old) =>
            new(number, at, leftStatus, old.ToDictionary(o => o.Column, o => o.Old));

        // Opened on day 1 in the backlog with 3 points, put in the sprint at 10:00, given 5 points on day 2, done on day 3.
        private static TicketTimeline Story() => new(Guid.NewGuid(), Day1, Sprint, 5m, Done, false,
        [
            Change(1, Day1.AddHours(1), null, (TicketColumns.Sprint, null)),
            Change(2, Day1.AddDays(1), null, (TicketColumns.StoryPoints, "3")),
            Change(3, Day1.AddDays(2), Open)
        ]);

        [Fact]
        public void A_ticket_is_at_each_moment_what_its_last_change_before_it_left()
        {
            var states = SprintHistory.StatesOf(Story());
            Assert.Null(SprintHistory.At(states, Day1.AddMinutes(-1))); // not opened yet
            var opened = SprintHistory.At(states, Day1.AddMinutes(30))!;
            Assert.Null(opened.Sprint);
            Assert.Equal(3m, opened.Points);
            Assert.Equal(Open, opened.Status);
            var planned = SprintHistory.At(states, Day1.AddHours(2))!;
            Assert.Equal(Sprint, planned.Sprint);
            Assert.Equal(3m, planned.Points);
            Assert.Equal(Open, planned.Status);
            var now = SprintHistory.At(states, Day1.AddDays(3))!;
            Assert.Equal(Sprint, now.Sprint);
            Assert.Equal(5m, now.Points);
            Assert.Equal(Done, now.Status);
        }

        [Fact]
        public void The_burndown_rises_with_a_ticket_added_and_falls_when_it_is_done()
        {
            var started = Day1.AddMinutes(30); // before the story was put in
            var others = new TicketTimeline(Guid.NewGuid(), Day1.AddMinutes(-10), Sprint, 2m, Open, false, []);
            var tickets = new[] { SprintHistory.StatesOf(Story()), SprintHistory.StatesOf(others) };
            Assert.Equal(2m, SprintHistory.PointsAt(tickets, Sprint, started, IsDone, open: true));
            var days = SprintHistory.Burndown(tickets, Sprint, started, Day1.AddDays(3), IsDone);
            Assert.Equal(new[] { 5m, 7m, 2m, 2m }, days.Select(d => d.Remaining).ToArray()); // added (3), re-estimated (5), done
        }

        [Fact]
        public void A_removed_ticket_or_one_taken_out_no_longer_counts()
        {
            var removed = new TicketTimeline(Guid.NewGuid(), Day1, Sprint, 4m, Open, true, [Change(1, Day1.AddDays(1), null, (TicketColumns.Deleted, "0"))]);
            var takenOut = new TicketTimeline(Guid.NewGuid(), Day1, null, 1m, Open, false, [Change(1, Day1.AddDays(1), null, (TicketColumns.Sprint, Sprint.ToString()))]);
            var tickets = new[] { SprintHistory.StatesOf(removed), SprintHistory.StatesOf(takenOut) };
            Assert.Equal(5m, SprintHistory.PointsAt(tickets, Sprint, Day1.AddHours(1), IsDone, open: true));
            Assert.Equal(0m, SprintHistory.PointsAt(tickets, Sprint, Day1.AddDays(1).AddHours(1), IsDone, open: true));
        }

        [Fact]
        public void A_completed_sprint_ends_with_the_points_its_completion_moved_on()
        {
            var started = Day1.AddHours(2);
            var closed = Day1.AddDays(1).AddHours(3);
            // Unfinished: moved to the backlog by the completion, at the sprint's very moment; taken out an hour before: gone.
            var unfinished = new TicketTimeline(Guid.NewGuid(), Day1, null, 8m, Open, false, [Change(1, closed, null, (TicketColumns.Sprint, Sprint.ToString()))]);
            var takenOut = new TicketTimeline(Guid.NewGuid(), Day1, null, 2m, Open, false, [Change(1, closed.AddHours(-1), null, (TicketColumns.Sprint, Sprint.ToString()))]);
            var tickets = new[] { SprintHistory.StatesOf(unfinished), SprintHistory.StatesOf(takenOut) };
            var days = SprintHistory.Burndown(tickets, Sprint, started, closed, IsDone, completed: true);
            Assert.Equal(new[] { 10m, 8m }, days.Select(d => d.Remaining).ToArray());
            // Read as a moment like any other, the completion's own move would have emptied the sprint.
            Assert.Equal(0m, SprintHistory.PointsAt(tickets, Sprint, closed, IsDone, open: true));
        }

        [Fact]
        public void Velocity_is_the_points_at_the_start_and_the_done_points_at_the_close()
        {
            var started = Day1.AddHours(2);
            var closed = Day1.AddDays(3);
            // Unfinished at the close: taken out of the sprint at that very second, as completing a sprint does.
            var unfinished = new TicketTimeline(Guid.NewGuid(), Day1, null, 8m, Open, false, [Change(1, closed, null, (TicketColumns.Sprint, Sprint.ToString()))]);
            // Re-estimated after the close: the sprint's numbers do not change.
            var story = Story() with { Points = 13m, Changes = [.. Story().Changes, Change(4, closed.AddDays(1), null, (TicketColumns.StoryPoints, "5"))] };
            var tickets = new[] { SprintHistory.StatesOf(story), SprintHistory.StatesOf(unfinished) };
            var (committed, completed) = SprintHistory.Velocity(tickets, Sprint, started, closed, IsDone);
            Assert.Equal(11m, committed); // 3 + 8 when it started
            Assert.Equal(5m, completed);  // the story, done, at 5 points when it closed
        }
    }
}
