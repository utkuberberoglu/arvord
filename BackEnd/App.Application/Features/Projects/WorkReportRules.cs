using System.Globalization;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// What the work reports read from a ticket's states (SprintHistory.StatesOf; owner, 2026-12-10, README "To do" 6 C-F):
    /// when it got done, when work on it started, how long that took, when it was resolved - all derived, nothing stored.
    /// Done and "not started" are the status's category; days are UTC days, as the sprint reports'.
    /// </summary>
    public static class WorkReportRules
    {
        /// <summary>Where the ticket ended up done: the start of its last stretch in a done status; null when it is not done now (or removed).</summary>
        public static DateTime? DoneAt(IReadOnlyList<TicketState> states, Func<Guid, bool> isDone)
        {
            if (states.Count == 0 || states[^1].Removed || !isDone(states[^1].Status))
                return null;
            var i = states.Count - 1;
            while (i > 0 && isDone(states[i - 1].Status) && !states[i - 1].Removed)
                i--;
            return states[i].From;
        }

        /// <summary>
        /// When work on it began: its first state in a status of work - neither "to do" nor done (its opening, when it was
        /// opened there); null when it never was in one (it went from "to do" straight to done).
        /// </summary>
        public static DateTime? StartedAt(IReadOnlyList<TicketState> states, Func<Guid, bool> isToDo, Func<Guid, bool> isDone) =>
            states.FirstOrDefault(s => !isToDo(s.Status) && !isDone(s.Status))?.From;

        /// <summary>How many days the work took, one decimal: from its start (or, never started, its opening) to done.</summary>
        public static decimal? CycleDays(IReadOnlyList<TicketState> states, Func<Guid, bool> isDone, Func<Guid, bool> isToDo)
        {
            if (DoneAt(states, isDone) is not DateTime done)
                return null;
            var start = StartedAt(states, isToDo, isDone) ?? states[0].From;
            return Math.Round((decimal)Math.Max(0, (done - start).TotalDays), 1);
        }

        /// <summary>Each moment the ticket went into a done status from one that was not (resolved), oldest first.</summary>
        public static List<DateTime> Resolutions(IReadOnlyList<TicketState> states, Func<Guid, bool> isDone)
        {
            var moments = new List<DateTime>();
            for (var i = 1; i < states.Count; i++)
                if (!states[i].Removed && isDone(states[i].Status) && !isDone(states[i - 1].Status))
                    moments.Add(states[i].From);
            return moments;
        }

        /// <summary>What the ticket was at the end of a day (UTC); null when it was not opened yet or was removed.</summary>
        public static TicketState? AtEndOf(IReadOnlyList<TicketState> states, DateTime day) =>
            SprintHistory.At(states, day.Date.AddDays(1).AddTicks(-1)) is { Removed: false } state ? state : null;

        /// <summary>The days from the first to the last, both in.</summary>
        public static IEnumerable<DateTime> Days(DateTime first, DateTime last)
        {
            for (var day = first.Date; day <= last.Date; day = day.AddDays(1))
                yield return day;
        }

        /// <summary>A day's ISO week ("2026-W49"): the time report's week.</summary>
        public static string WeekOf(DateTime day) =>
            $"{ISOWeek.GetYear(day).ToString(CultureInfo.InvariantCulture)}-W{ISOWeek.GetWeekOfYear(day).ToString("00", CultureInfo.InvariantCulture)}";

        /// <summary>The middle of the values (the mean of the two middle ones when they are even); null when there are none.</summary>
        public static decimal? Median(IReadOnlyCollection<decimal> values)
        {
            if (values.Count == 0)
                return null;
            var sorted = values.OrderBy(v => v).ToList();
            var half = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[half] : Math.Round((sorted[half - 1] + sorted[half]) / 2, 1);
        }
    }
}
