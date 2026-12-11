using App.Application.Texts;
using App.Domain.Entities;
using System.Globalization;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The columns of a ticket whose earlier value its history keeps, by their column name (ProjectTicketChangeItems.Field),
    /// each with its value as text and the name people know it by. The one list both sides use: TicketBook writes what a
    /// change replaced, the ticket page reads it back. The status is kept apart, typed (ProjectTicketChange.Oldstatusid);
    /// the rank and the row's own times are not history.
    /// </summary>
    public static class TicketColumns
    {
        public const string Title = "Title";
        public const string Description = "Description";
        public const string Type = "TicketTypeId";
        public const string Priority = "TicketPriorityId";
        public const string Parent = "ParentTicketId";
        public const string DueDate = "DueDate";
        public const string Owner = "OwnerUserId";
        public const string Sprint = "ProjectSprintId";
        public const string StoryPoints = "StoryPoints";
        public const string Estimate = "EstimateMinutes";
        public const string Deleted = "IsDeleted";
        public const string Resolution = "TicketResolutionId";
        public const string StartDate = "StartDate";
        public const string Flagged = "IsFlagged";
        public const string Remaining = "RemainingMinutes";
        public const string Environment = "Environment";
        public const string Project = "ProjectId";
        public const string Number = "Number";

        /// <summary>A day as the history keeps it.</summary>
        public const string DayFormat = "yyyy-MM-dd";

        public static IReadOnlyList<(string Column, string Label, Func<ProjectTicket, string?> Value)> Recorded =>
        [
            (Title, Text.Of("tickets.columnTitle"), t => t.Title),
            (Description, Text.Of("tickets.columnDescription"), t => t.Description),
            (Type, Text.Of("tickets.columnType"), t => t.Tickettypeid.ToString()),
            (Priority, Text.Of("tickets.columnPriority"), t => t.Ticketpriorityid?.ToString()),
            (Parent, Text.Of("tickets.columnParent"), t => t.Parentticketid?.ToString()),
            (DueDate, Text.Of("tickets.columnDueDate"), t => t.Duedate?.ToString(DayFormat, CultureInfo.InvariantCulture)),
            (Owner, Text.Of("tickets.columnAssignee"), t => t.Owneruserid?.ToString()),
            (Sprint, Text.Of("tickets.columnSprint"), t => t.Projectsprintid?.ToString()),
            (StoryPoints, Text.Of("tickets.columnStoryPoints"), t => t.Storypoints?.ToString("0.#", CultureInfo.InvariantCulture)), // 3 and 3.0 are the same value
            (Estimate, Text.Of("tickets.columnEstimate"), t => t.Estimateminutes?.ToString(CultureInfo.InvariantCulture)),
            (Deleted, Text.Of("tickets.columnRemoved"), t => t.Isdeleted ? "1" : "0"),
            (Resolution, Text.Of("tickets.columnResolution"), t => t.Ticketresolutionid?.ToString()),
            (StartDate, Text.Of("tickets.columnStartDate"), t => t.Startdate?.ToString(DayFormat, CultureInfo.InvariantCulture)),
            (Flagged, Text.Of("tickets.columnFlagged"), t => t.Isflagged ? "1" : "0"),
            (Remaining, Text.Of("tickets.columnRemaining"), t => t.Remainingminutes?.ToString(CultureInfo.InvariantCulture)),
            (Environment, Text.Of("tickets.columnEnvironment"), t => t.Environment),
            (Project, Text.Of("tickets.columnProject"), t => t.Projectid.ToString()),
            (Number, Text.Of("tickets.columnNumber"), t => t.Number.ToString(CultureInfo.InvariantCulture)),
        ];

        /// <summary>A ticket's recorded columns as they are now.</summary>
        public static Dictionary<string, string?> Snapshot(ProjectTicket ticket) =>
            Recorded.ToDictionary(r => r.Column, r => r.Value(ticket));

        public static string LabelOf(string column) =>
            Recorded.FirstOrDefault(r => r.Column == column).Label ?? column;
    }
}
