using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Realtime;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>The work tracker's news on the live connection (the content always comes from the API).</summary>
    public static class TicketNewsTypes
    {
        /// <summary>{ projectId, ticketId }: a project's tickets, sprints or board changed (ticketId null: not one ticket's).</summary>
        public const string Changed = "ticket.changed";
    }

    /// <summary>
    /// Tells the open screens that a project changed (2026-11-06, the work tracker at full parity: boards, backlogs, lists
    /// and tickets follow each other's changes, as they do in a shared tool). Called after the change is saved; the news
    /// goes only to the people online who may browse the project - the rule is ProjectAccess, as for every read.
    /// </summary>
    public interface ITicketNews
    {
        Task ChangedAsync(Guid projectId, Guid? ticketId = null);
    }

    public sealed class TicketNews(
        IPresence presence,
        IRealtime realtime,
        IPermissionResolver permissionResolver,
        IProjectAccess projectAccess,
        IUserRepository userRepository,
        IGenericRepository<Project> projectRepository) : ITicketNews
    {
        public async Task ChangedAsync(Guid projectId, Guid? ticketId = null)
        {
            var online = presence.Online().ToList();
            if (online.Count == 0 || await projectRepository.GetByIdAsync(projectId) is not { Isdeleted: false } project)
                return;
            var grants = await permissionResolver.LoadAsync();
            var to = userRepository.Where(u => online.Contains(u.Id) && !u.Isdeleted).ToList()
                .Where(u => projectAccess.RightsOf(grants, u, project).CanBrowse)
                .Select(u => u.Id)
                .ToList();
            if (to.Count > 0)
                realtime.Send(to, new RealtimeEvent(TicketNewsTypes.Changed, new { projectId, ticketId }));
        }
    }
}
