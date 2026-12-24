using App.Application.Contracts.Persistence;
using App.Application.Features.Engine;

namespace App.Application.Features.Assignments
{
    /// <summary>
    /// "May this person start this process?" (user decision 2026-10-04): the start step's list in the live design -
    /// Everyone, departments, positions, people, less the ones left out - answered by the one assignment rule
    /// (Assignees.CanStart). Not a permission: the process's design says it. The start form, the engine, the menu
    /// and the process page ask here.
    /// </summary>
    public interface IStartAccess
    {
        Task<bool> CanStartAsync(Guid templateId, Guid userId);

        /// <summary>Of these processes, the ones the person may start (the menu: one organization read for all).</summary>
        Task<HashSet<Guid>> StartableByAsync(IEnumerable<Guid> templateIds, Guid userId);
    }

    public class StartAccess(ITemplateWorkflowRepository templateRepository, IAssigneeResolver assigneeResolver) : IStartAccess
    {
        public async Task<bool> CanStartAsync(Guid templateId, Guid userId) =>
            (await StartableByAsync([templateId], userId)).Contains(templateId);

        // Only the start steps and their lists are read (one query), and the organization once.
        public async Task<HashSet<Guid>> StartableByAsync(IEnumerable<Guid> templateIds, Guid userId)
        {
            var starts = await templateRepository.GetStartStepsAsync(templateIds.ToList());
            if (starts.Count == 0)
                return [];
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            return starts.Where(s => assignees.CanStart(s, userId)).Select(s => s.Templateworkflowid).ToHashSet();
        }
    }
}
