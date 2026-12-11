using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Caching;
using App.Application.Features.InstanceFlow.Dto;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>A workflow's moves with who may take each, as the workflow editor shows them, and the targets it offers.</summary>
    public sealed record MoveWho(IReadOnlyDictionary<Guid, List<FlowAssigneeDto>> ByList, List<FlowAssigneeDto> Choices)
    {
        /// <summary>The move's list as rows to show (none: whoever may move tickets).</summary>
        public List<FlowAssigneeDto> Of(TicketWorkflowTransition transition) =>
            transition.Assignmentid is Guid list && ByList.TryGetValue(list, out var rows) ? rows : [];
    }

    /// <summary>
    /// Who may take a ticket move (owner's decision 2026-12-10): a move may hold its own list
    /// (TicketWorkflowTransitions.AssignmentId - people, positions, departments, denial winning; Grants.Lets); without one,
    /// everyone. It narrows the project's ticket.transition permission, which the callers check first. Nobody takes a move into a
    /// passive status (2026-12-10: a status retired - the tickets in it may still leave). The one place that answers it - the
    /// screens offer only these moves (TicketFlow.MovesFrom) and TicketBook.MoveAsync takes no other - and that reads the lists for
    /// the workflow editor (TicketWorkflowBook writes them).
    /// </summary>
    public interface ITicketMoveRights
    {
        /// <summary>
        /// Whether the person may take each of these moves: their lists read once; the grants loaded only when one of them
        /// has a list and the caller has none at hand.
        /// </summary>
        Task<Func<TicketWorkflowTransition, bool>> ForAsync(User user, IReadOnlyCollection<TicketWorkflowTransition> transitions, Grants? grants = null);

        /// <summary>The moves' lists as the editor shows them, and what it may put on one (people, positions, departments).</summary>
        Task<MoveWho> WhoAsync(IReadOnlyCollection<TicketWorkflowTransition> transitions);
    }

    public sealed class TicketMoveRights(IGenericRepository<Assignee> assigneeRepository, IPermissionResolver permissionResolver,
        IOrganizationRows organization, IGenericRepository<TicketStatus> statusRepository) : ITicketMoveRights
    {
        public async Task<Func<TicketWorkflowTransition, bool>> ForAsync(User user, IReadOnlyCollection<TicketWorkflowTransition> transitions, Grants? grants = null)
        {
            var targets = transitions.Select(t => t.Tostatusid).Distinct().ToList();
            var passive = targets.Count == 0 ? []
                : statusRepository.Where(s => targets.Contains(s.Id) && s.Ispassive).Select(s => s.Id).ToHashSet();
            var rows = ListsOf(transitions);
            if (rows.Count == 0)
                return transition => !passive.Contains(transition.Tostatusid);
            var decide = grants ?? await permissionResolver.LoadAsync();
            return transition => !passive.Contains(transition.Tostatusid)
                && (transition.Assignmentid is not Guid list || decide.Lets(user, rows[list].ToList()));
        }

        public async Task<MoveWho> WhoAsync(IReadOnlyCollection<TicketWorkflowTransition> transitions)
        {
            var org = await organization.GetAsync();
            var assignees = Assignees.OrganizationOnly(org.Users, org.Positions, org.Departments);
            var byList = ListsOf(transitions).ToDictionary(g => g.Key,
                g => g.OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(assignees.Target).ToList());
            return new MoveWho(byList, assignees.Choices(org.Users, org.Positions, org.Departments, AssigneeTypes.People));
        }

        // The rows of the moves' lists, by list.
        private ILookup<Guid, Assignee> ListsOf(IReadOnlyCollection<TicketWorkflowTransition> transitions)
        {
            var listIds = transitions.Where(t => t.Assignmentid != null).Select(t => t.Assignmentid!.Value).Distinct().ToList();
            return listIds.Count == 0
                ? Array.Empty<Assignee>().ToLookup(a => a.Assignmentid)
                : assigneeRepository.Where(a => listIds.Contains(a.Assignmentid)).ToList().ToLookup(a => a.Assignmentid);
        }
    }
}
