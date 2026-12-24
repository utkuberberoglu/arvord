using App.Application.Texts;
namespace App.Application.Features.Projects
{
    /// <summary>The three rights everything in a project starts from (ProjectAccess): see it, work in it, administer it.</summary>
    public enum ProjectRight
    {
        Browse,
        Work,
        Admin
    }

    /// <summary>One thing a person may do in a project (2026-11-06, the work tracking plan's P1c): its code, what the screens call it, and the right it follows while no rule is written for it.</summary>
    public sealed record TicketPermissionInfo(string Code, string Label, string Group, string Description, ProjectRight Base);

    /// <summary>
    /// The project's detailed permissions (2026-11-06): each one is a Permissions rule like any other - a project's own, else
    /// the general one - and, while neither is written, it follows its base right, so a project behaves exactly as before
    /// until someone narrows or widens one. The lead and the administrators may do everything; an archived project nothing;
    /// nobody who cannot browse the project anything there (a rule never reaches past browse).
    /// The one evaluator is ProjectAccess.RightsOf (ProjectRights.May).
    /// </summary>
    public static class TicketPermissions
    {
        public const string Create = "ticket.create";
        public const string Edit = "ticket.edit";
        public const string Transition = "ticket.transition";
        public const string Assign = "ticket.assign";
        public const string Assignable = "ticket.assignable";
        public const string Schedule = "ticket.schedule";
        public const string Link = "ticket.link";
        public const string Delete = "ticket.delete";
        public const string Watchers = "ticket.watchers";
        public const string CommentAdd = "comment.add";
        public const string CommentEditOwn = "comment.edit.own";
        public const string CommentEditAll = "comment.edit.all";
        public const string CommentDeleteOwn = "comment.delete.own";
        public const string CommentDeleteAll = "comment.delete.all";
        public const string FileAdd = "file.add";
        public const string FileDeleteOwn = "file.delete.own";
        public const string FileDeleteAll = "file.delete.all";
        public const string WorklogAdd = "worklog.add";
        public const string WorklogDeleteOwn = "worklog.delete.own";
        public const string WorklogDeleteAll = "worklog.delete.all";
        public const string Sprints = "project.sprints";

        /// <summary>The permission a change of one of a ticket's fields (TicketFields) asks.</summary>
        public static string ForField(string? field) => field?.Trim().ToLowerInvariant() switch
        {
            TicketFields.Owner => Assign,
            TicketFields.DueDate or TicketFields.StartDate => Schedule,
            TicketFields.Resolution => Transition,
            _ => Edit
        };

        public static IReadOnlyList<TicketPermissionInfo> All =>
        [
            new(Create, Text.Of("projects.createTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.createTicketsAbout"), ProjectRight.Work),
            new(Edit, Text.Of("projects.editTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.editTicketsAbout"), ProjectRight.Work),
            new(Transition, Text.Of("projects.moveTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.moveTicketsAbout"), ProjectRight.Work),
            new(Assign, Text.Of("projects.assignTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.assignTicketsAbout"), ProjectRight.Work),
            new(Assignable, Text.Of("projects.canBeAssigned"), Text.Of("projects.groupTickets"), Text.Of("projects.canBeAssignedAbout"), ProjectRight.Work),
            new(Schedule, Text.Of("projects.planTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.planTicketsAbout"), ProjectRight.Work),
            new(Link, Text.Of("projects.linkTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.linkTicketsAbout"), ProjectRight.Work),
            new(Watchers, Text.Of("projects.manageWatchers"), Text.Of("projects.groupTickets"), Text.Of("projects.manageWatchersAbout"), ProjectRight.Work),
            new(Delete, Text.Of("projects.deleteTickets"), Text.Of("projects.groupTickets"), Text.Of("projects.deleteTicketsAbout"), ProjectRight.Admin),
            new(CommentAdd, Text.Of("projects.addComments"), Text.Of("projects.groupComments"), Text.Of("projects.addCommentsAbout"), ProjectRight.Work),
            new(CommentEditOwn, Text.Of("projects.editOwnComments"), Text.Of("projects.groupComments"), Text.Of("projects.editOwnCommentsAbout"), ProjectRight.Work),
            new(CommentEditAll, Text.Of("projects.editAllComments"), Text.Of("projects.groupComments"), Text.Of("projects.editAllCommentsAbout"), ProjectRight.Admin),
            new(CommentDeleteOwn, Text.Of("projects.deleteOwnComments"), Text.Of("projects.groupComments"), Text.Of("projects.deleteOwnCommentsAbout"), ProjectRight.Work),
            new(CommentDeleteAll, Text.Of("projects.deleteAllComments"), Text.Of("projects.groupComments"), Text.Of("projects.deleteAllCommentsAbout"), ProjectRight.Admin),
            new(FileAdd, Text.Of("projects.addAttachments"), Text.Of("projects.groupAttachments"), Text.Of("projects.addAttachmentsAbout"), ProjectRight.Work),
            new(FileDeleteOwn, Text.Of("projects.deleteOwnAttachments"), Text.Of("projects.groupAttachments"), Text.Of("projects.deleteOwnAttachmentsAbout"), ProjectRight.Work),
            new(FileDeleteAll, Text.Of("projects.deleteAllAttachments"), Text.Of("projects.groupAttachments"), Text.Of("projects.deleteAllAttachmentsAbout"), ProjectRight.Work),
            new(WorklogAdd, Text.Of("projects.logWork"), Text.Of("projects.groupTimeTracking"), Text.Of("projects.logWorkAbout"), ProjectRight.Work),
            new(WorklogDeleteOwn, Text.Of("projects.deleteOwnWorkLogs"), Text.Of("projects.groupTimeTracking"), Text.Of("projects.deleteOwnWorkLogsAbout"), ProjectRight.Work),
            new(WorklogDeleteAll, Text.Of("projects.deleteAllWorkLogs"), Text.Of("projects.groupTimeTracking"), Text.Of("projects.deleteAllWorkLogsAbout"), ProjectRight.Admin),
            new(Sprints, Text.Of("projects.manageSprints"), Text.Of("projects.groupPlanning"), Text.Of("projects.manageSprintsAbout"), ProjectRight.Admin),
        ];

        public static TicketPermissionInfo? Of(string? code) => All.FirstOrDefault(p => p.Code == code);
    }
}
