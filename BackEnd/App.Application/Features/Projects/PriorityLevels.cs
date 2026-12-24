using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// A priority's colour level on the board and in the backlog (redesign 2026-10-29): 1 = the most important ... 5 = the
    /// least, from its place in the list (TicketPriorities.SortOrder), spread over however many priorities the company keeps
    /// (three: 1, 3, 5). Derived on every read, never stored; the names stay the company's. A deleted priority has none.
    /// </summary>
    public static class PriorityLevels
    {
        public const int Count = 5;

        /// <summary>Each priority's level, by its Id.</summary>
        public static Dictionary<Guid, int> Of(IEnumerable<TicketPriority> priorities)
        {
            var ordered = priorities.Where(p => !p.Isdeleted).OrderBy(p => p.Sortorder).ThenBy(p => p.Name).Select(p => p.Id).ToList();
            return ordered
                .Select((id, i) => (id, Level: ordered.Count == 1 ? 1 : 1 + (int)Math.Round(i * (Count - 1) / (double)(ordered.Count - 1))))
                .ToDictionary(p => p.id, p => p.Level);
        }

        /// <summary>The level of a ticket's priority (null: none, or deleted).</summary>
        public static int? LevelOf(this Dictionary<Guid, int> levels, Guid? priorityId) =>
            priorityId is Guid id && levels.TryGetValue(id, out var level) ? level : null;
    }
}
