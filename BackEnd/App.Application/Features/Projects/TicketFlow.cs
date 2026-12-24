using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>A move a ticket may make from where it is: the transition, its name (what the button says) and where it leads.</summary>
    public sealed record TicketMove(Guid TransitionId, string Name, Guid ToStatusId);

    /// <summary>
    /// The one place that reads a ticket workflow: the statuses it has and the moves it allows from a status. A
    /// workflow's statuses are its initial one and its transitions' ends (they are stored nowhere else); a move without
    /// a transition cannot be made. A transition "from any status" (Fromstatusid null) counts from every status.
    /// </summary>
    public static class TicketFlow
    {
        /// <summary>
        /// The moves from a status, one per target: not the ones that lead to where the ticket already is; a transition
        /// from that very status comes before a "from any status" one to the same place. mayTake: only the moves the
        /// person may take (ITicketMoveRights; null: every one).
        /// </summary>
        public static List<TicketMove> MovesFrom(IEnumerable<TicketWorkflowTransition> transitions, Guid statusId,
            Func<TicketWorkflowTransition, bool>? mayTake = null) =>
            transitions.Where(t => From(t, statusId) && t.Tostatusid != statusId && (mayTake?.Invoke(t) ?? true))
                .GroupBy(t => t.Tostatusid)
                .Select(g => g.OrderBy(t => t.Fromstatusid is null).First())
                .Select(t => new TicketMove(t.Id, t.Name, t.Tostatusid))
                .ToList();

        /// <summary>Whether the transition may be taken from the status.</summary>
        public static bool From(TicketWorkflowTransition transition, Guid statusId) =>
            transition.Fromstatusid is null || transition.Fromstatusid == statusId;

        /// <summary>The statuses of a workflow, the initial one first.</summary>
        public static List<Guid> StatusesOf(TicketWorkflow workflow, IEnumerable<TicketWorkflowTransition> transitions) =>
            new[] { workflow.Initialstatusid }
                .Concat(transitions.SelectMany(t => t.Fromstatusid is Guid from ? new[] { from, t.Tostatusid } : [t.Tostatusid]))
                .Distinct()
                .ToList();
    }
}
