using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// A project's board in one place (one board per project): its columns, which status shows in which column, and the
    /// columns a new project starts with. A card's column is its status's column; a status without one is not on the
    /// board.
    /// </summary>
    public static class BoardLayout
    {
        /// <summary>
        /// The board a new project starts with: a column for each status its workflow has, named after it, in the order
        /// work flows - to do, in progress, done; the workflow's initial status first.
        /// </summary>
        public static List<ProjectBoardColumn> ColumnsFor(Guid projectId, IReadOnlyList<TicketStatus> statuses, Guid initialStatusId, DateTime now) =>
            statuses.OrderBy(s => Place(s.Category)).ThenBy(s => s.Id != initialStatusId).ThenBy(s => s.Name)
                .Select((status, index) =>
                {
                    var column = new ProjectBoardColumn
                    {
                        Id = Guid.NewGuid(),
                        Projectid = projectId,
                        Name = status.Name,
                        Sortorder = index + 1,
                        Createdat = now
                    };
                    column.Statuses.Add(new ProjectBoardColumnStatus { Projectid = projectId, Ticketstatusid = status.Id, Createdat = now });
                    return column;
                })
                .ToList();

        /// <summary>Status → the column it shows in.</summary>
        public static Dictionary<Guid, Guid> ColumnOf(IEnumerable<ProjectBoardColumnStatus> mapping) =>
            mapping.ToDictionary(m => m.Ticketstatusid, m => m.Projectboardcolumnid);

        private static int Place(TicketStatusCategory category) => category switch
        {
            TicketStatusCategory.ToDo => 0,
            TicketStatusCategory.InProgress => 1,
            _ => 2
        };

        /// <summary>A column over its limit: more cards than it should hold (every card in it counts; a warning only, never refused).</summary>
        public static bool OverLimit(int cards, int? limit) => limit is int most && cards > most;

        public const int MostLimit = 999;
    }
}
