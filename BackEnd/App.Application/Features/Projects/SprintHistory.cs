using System.Globalization;

namespace App.Application.Features.Projects
{
    /// <summary>What a ticket was from a moment on: its sprint, its points, its status, removed or not.</summary>
    public sealed record TicketState(DateTime From, Guid? Sprint, decimal? Points, Guid Status, bool Removed);

    /// <summary>A change of a ticket as its history keeps it: when, the status it left (null: none), the old values of the columns it changed.</summary>
    public sealed record TicketChangeRecord(int Number, DateTime At, Guid? LeftStatus, IReadOnlyDictionary<string, string?> OldValues);

    /// <summary>A ticket as it is now, with its history.</summary>
    public sealed record TicketTimeline(Guid TicketId, DateTime CreatedAt, Guid? Sprint, decimal? Points, Guid Status, bool Removed, IReadOnlyList<TicketChangeRecord> Changes);

    /// <summary>A day of a burndown: the points still open in the sprint at its end.</summary>
    public sealed record SprintDay(DateTime Day, decimal Remaining);

    /// <summary>
    /// A sprint's numbers from the tickets' history (2026-11-06; nothing is stored for them). The history keeps a changed
    /// column's old value (the new one is the next change's old value, or the ticket's row now), so a ticket is walked back
    /// from now: each change, newest first, says what the ticket was from that moment on, then undoes itself. A state at a
    /// moment is the last one that began at or before it; before it was opened the ticket was not there. Done is the
    /// status's category (a status keeps its category). A sprint's completion moves its unfinished tickets on at the
    /// sprint's very moment (BacklogService gives the changes the moment it stores): at its end such a ticket is counted
    /// as it was just before it left. The one place burndown and velocity are counted.
    /// </summary>
    public static class SprintHistory
    {
        /// <summary>The ticket's states, oldest first (the first from when it was opened).</summary>
        public static List<TicketState> StatesOf(TicketTimeline ticket)
        {
            var states = new List<TicketState>();
            var (sprint, points, status, removed) = (ticket.Sprint, ticket.Points, ticket.Status, ticket.Removed);
            foreach (var change in ticket.Changes.OrderByDescending(c => c.Number))
            {
                states.Add(new TicketState(change.At, sprint, points, status, removed));
                if (change.OldValues.TryGetValue(TicketColumns.Sprint, out var oldSprint))
                    sprint = Guid.TryParse(oldSprint, out var s) ? s : null;
                if (change.OldValues.TryGetValue(TicketColumns.StoryPoints, out var oldPoints))
                    points = decimal.TryParse(oldPoints, NumberStyles.Number, CultureInfo.InvariantCulture, out var p) ? p : null;
                if (change.OldValues.TryGetValue(TicketColumns.Deleted, out var oldRemoved))
                    removed = oldRemoved == "1";
                if (change.LeftStatus is Guid left)
                    status = left;
            }
            states.Add(new TicketState(ticket.CreatedAt, sprint, points, status, removed));
            states.Reverse();
            return states;
        }

        /// <summary>What the ticket was at that moment (null: not opened yet).</summary>
        public static TicketState? At(IReadOnlyList<TicketState> states, DateTime moment) =>
            states.LastOrDefault(s => s.From <= moment);

        /// <summary>
        /// What the ticket was when the sprint completed: as at that moment, but a ticket that left the sprint at that very
        /// moment - the completion moving it on - is what it was just before.
        /// </summary>
        public static TicketState? AtCompletion(IReadOnlyList<TicketState> states, Guid sprintId, DateTime completed)
        {
            var last = -1;
            for (var i = 0; i < states.Count && states[i].From <= completed; i++)
                last = i;
            if (last < 1)
                return last < 0 ? null : states[last];
            var (now, before) = (states[last], states[last - 1]);
            return now.From == completed && now.Sprint != sprintId && before.Sprint == sprintId ? before : now;
        }

        /// <summary>The points in the sprint at that moment - or (completion) when it completed: all of them, or (open) only those not done.</summary>
        public static decimal PointsAt(IEnumerable<IReadOnlyList<TicketState>> tickets, Guid sprintId, DateTime moment, Func<Guid, bool> isDone, bool open, bool completion = false) =>
            tickets.Select(states => completion ? AtCompletion(states, sprintId, moment) : At(states, moment))
                .Where(s => s is not null && s.Sprint == sprintId && !s.Removed && (!open || !isDone(s.Status)))
                .Sum(s => s!.Points ?? 0);

        /// <summary>The points still open at the end of each day (UTC) from the start to the end: the completion (completed), or now.</summary>
        public static List<SprintDay> Burndown(IEnumerable<IReadOnlyList<TicketState>> tickets, Guid sprintId, DateTime started, DateTime end, Func<Guid, bool> isDone, bool completed = false)
        {
            var all = tickets.ToList();
            var days = new List<SprintDay>();
            for (var day = started.Date; day <= end.Date; day = day.AddDays(1))
            {
                var last = day == end.Date;
                var moment = last ? end : day.AddDays(1).AddSeconds(-1);
                days.Add(new SprintDay(day, PointsAt(all, sprintId, moment, isDone, open: true, completion: last && completed)));
            }
            return days;
        }

        /// <summary>A closed sprint's velocity: the points in it when it started, and the done points in it when it completed.</summary>
        public static (decimal Committed, decimal Completed) Velocity(IEnumerable<IReadOnlyList<TicketState>> tickets, Guid sprintId, DateTime started, DateTime completed, Func<Guid, bool> isDone)
        {
            var all = tickets.ToList();
            var committed = PointsAt(all, sprintId, started, isDone, open: false);
            var completedPoints = all.Select(states => AtCompletion(states, sprintId, completed))
                .Where(s => s is not null && s.Sprint == sprintId && !s.Removed && isDone(s.Status))
                .Sum(s => s!.Points ?? 0);
            return (committed, completedPoints);
        }
    }
}
