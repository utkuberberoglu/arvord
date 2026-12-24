using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Notifications;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// One change for many tickets of a project: Change is status (a status Id), owner (a person Id; empty: nobody),
    /// priority, sprint (empty: the backlog), labels.add / labels.remove (one label name), fixversion (a version Id; empty:
    /// none), delete.
    /// </summary>
    public record TicketBulkRequest(List<Guid>? TicketIds, string? Change, string? Value);

    /// <summary>A ticket of a bulk change: Problem says why it was not changed (null: it was).</summary>
    public record TicketBulkResultDto
    {
        public Guid TicketId { get; set; }
        public string Key { get; set; } = string.Empty;
        public string? Problem { get; set; }
    }

    public record TicketBulkDto
    {
        public int Changed { get; set; }
        public List<TicketBulkResultDto> Results { get; set; } = new();
    }

    /// <summary>
    /// A bulk change on the Tickets list (2026-11-06): one change for up to 100 tickets of a project, each through its own
    /// writer (TicketBook, TicketParts) in its own save - its own history row, its own news -, so one that cannot change
    /// stops nothing and spoils nothing; the answer says, ticket by ticket, what happened. The permission is the one the
    /// same change asks on the ticket page (TicketPermissions.ForField; a move: Move, delete: Delete).
    /// </summary>
    public interface ITicketBulkService
    {
        Task<ServiceResult<TicketBulkDto>> ChangeAsync(string? code, TicketBulkRequest request);
    }

    public sealed class TicketBulkService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        ITicketBook ticketBook,
        ITicketParts parts,
        ITicketNotices notices,
        IProjectSetup setups,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketType> typeRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<ProjectTicketLabel> ticketLabelRepository,
        ITicketNews news,
        IUnitOfWork unitOfWork) : ITicketBulkService
    {
        public const int Most = 100;
        public const string Status = "status";
        public const string LabelsAdd = "labels.add";
        public const string LabelsRemove = "labels.remove";
        public const string FixVersion = "fixversion";
        public const string Delete = "delete";

        public async Task<ServiceResult<TicketBulkDto>> ChangeAsync(string? code, TicketBulkRequest request)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            if (projectAccess.Find(code) is not { } project)
                return Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound);
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            if (!rights.CanBrowse)
                return Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden);
            var ids = (request.TicketIds ?? []).Distinct().ToList();
            if (ids.Count == 0)
                return Fail(Text.Of("tickets.chooseTicketsFirst"));
            if (ids.Count > Most)
                return Fail(Text.Of("tickets.bulkMost", new { max = Most }));
            var change = request.Change?.Trim().ToLowerInvariant() ?? string.Empty;
            var needs = change switch
            {
                Status => TicketPermissions.Transition,
                Delete => TicketPermissions.Delete,
                LabelsAdd or LabelsRemove or FixVersion => TicketPermissions.Edit,
                TicketFields.Owner or TicketFields.Priority or TicketFields.Sprint => TicketPermissions.ForField(change),
                _ => null
            };
            if (needs is null)
                return Fail(Text.Of("tickets.notForMany"));
            if (!rights.May(needs))
                return Fail(project.Isarchived ? Text.Of("tickets.archivedReadOnly")
                    : Text.Of("tickets.missingPermission", new { permission = TicketPermissions.Of(needs)?.Label ?? needs }), HttpStatusCode.Forbidden);

            var projectId = project.Id;
            var tickets = ticketRepository.Where(t => ids.Contains(t.Id) && !t.Isdeleted && t.Projectid == projectId)
                .Select(t => new { t.Id, t.Number, t.Tickettypeid, t.Ticketstatusid, t.Owneruserid }).ToList().ToDictionary(t => t.Id);
            // Removed: the ones under others first (a sub-task before its ticket, a ticket before its epic).
            var kinds = typeRepository.Where(t => true).Select(t => new { t.Id, t.Kind }).ToList().ToDictionary(t => t.Id, t => t.Kind);
            var order = change == Delete
                ? ids.OrderBy(id => tickets.TryGetValue(id, out var t) && kinds.TryGetValue(t.Tickettypeid, out var k)
                    ? k switch { TicketTypeKind.SubTask => 0, TicketTypeKind.Standard => 1, _ => 2 } : 3).ToList()
                : ids;
            var flowOf = change == Status
                ? projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(project)).ToList().ToDictionary(t => t.Tickettypeid, t => t.Ticketworkflowid)
                : new Dictionary<Guid, Guid>();
            var statusName = change == Status && Guid.TryParse(request.Value, out var wantedStatus)
                ? statusRepository.Where(s => s.Id == wantedStatus).Select(s => s.Name).FirstOrDefault()
                : null;

            var answer = new TicketBulkDto();
            foreach (var id in order)
            {
                if (!tickets.TryGetValue(id, out var ticket))
                {
                    answer.Results.Add(new TicketBulkResultDto { TicketId = id, Problem = Text.Of("tickets.notInProject") });
                    continue;
                }
                var key = TicketKeys.Of(project.Code, ticket.Number);
                TicketProblem? problem;
                try
                {
                    problem = change switch
                    {
                        Status => await MoveAsync(project, ticket.Id, ticket.Tickettypeid, ticket.Ticketstatusid, request.Value, statusName, flowOf, user),
                        Delete => await ticketBook.DeleteAsync(project, ticket.Id, user),
                        LabelsAdd or LabelsRemove => await LabelAsync(project, ticket.Id, request.Value, change == LabelsAdd),
                        FixVersion => await parts.SetVersionsAsync(project, ticket.Id, TicketVersionKinds.Fix,
                            Guid.TryParse(request.Value, out var version) ? new List<Guid> { version } : new List<Guid>()),
                        _ => await ticketBook.SetAsync(project, ticket.Id, change, request.Value, user)
                    };
                    if (problem is null && change == TicketFields.Owner && Guid.TryParse(request.Value, out var owner) && owner != ticket.Owneruserid)
                        await notices.AssignedAsync(ticket.Id, user);
                    // The ticket's own rows (TicketParts) tell nobody themselves; TicketBook does.
                    if (problem is null && change is LabelsAdd or LabelsRemove or FixVersion)
                        await news.ChangedAsync(projectId, ticket.Id);
                }
                finally
                {
                    unitOfWork.Discard(); // the next ticket starts clean, whatever this one left
                }
                if (problem is null)
                    answer.Changed++;
                answer.Results.Add(new TicketBulkResultDto { TicketId = id, Key = key, Problem = problem?.Message });
            }
            return ServiceResult<TicketBulkDto>.Success(answer);
        }

        // To a status: the move there from where the ticket is now, in its type's workflow.
        private async Task<TicketProblem?> MoveAsync(Project project, Guid ticketId, Guid typeId, Guid statusId, string? value, string? statusName,
            Dictionary<Guid, Guid> flowOf, User user)
        {
            if (!Guid.TryParse(value, out var to) || statusName is null)
                return new(Text.Of("tickets.chooseStatus"));
            if (statusId == to)
                return new(Text.Of("tickets.alreadyIn", new { status = statusName }));
            if (!flowOf.TryGetValue(typeId, out var flow))
                return new(Text.Of("tickets.typeNoWorkflow"));
            var move = TicketFlow.MovesFrom(transitionRepository.Where(t => t.Ticketworkflowid == flow).ToList(), statusId).FirstOrDefault(m => m.ToStatusId == to);
            return move is null
                ? new(Text.Of("tickets.noMoveTo", new { status = statusName }))
                : await ticketBook.MoveAsync(project, ticketId, move.TransitionId, null, null, user);
        }

        // One label put on or taken off; the ticket's other labels stay.
        private async Task<TicketProblem?> LabelAsync(Project project, Guid ticketId, string? name, bool add)
        {
            var label = name?.Trim() ?? string.Empty;
            if (label.Length == 0)
                return new(Text.Of("tickets.writeLabel"));
            var worn = ticketLabelRepository.Where(l => l.Projectticketid == ticketId).Select(l => l.Label!.Name).ToList();
            var wanted = add
                ? worn.Append(label).ToList()
                : worn.Where(n => !string.Equals(n, label, StringComparison.OrdinalIgnoreCase)).ToList();
            return await parts.SetLabelsAsync(project, ticketId, wanted);
        }

        private static ServiceResult<TicketBulkDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<TicketBulkDto>.Fail(message, status);
    }
}
