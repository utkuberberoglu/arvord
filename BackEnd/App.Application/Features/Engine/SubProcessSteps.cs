using App.Application.Contracts.Persistence;
using App.Application.Features.Versions;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// The steps that move on by themselves once the sub-processes they started have all finished (user decision 2026-11-15;
    /// TemplateWorkflowSteps.SubProcessesDoneActionId): which waiting steps are ready. The timer runner (WebApp.API) asks
    /// every interval and lets the engine take each one's action (IWorkflowEngine.SubProcessesDoneActAsync), every step in its
    /// own scope; why one could not act is written as a timer's is (IStepTimers.RecordProblemAsync) and it is not tried again.
    /// </summary>
    public interface ISubProcessSteps
    {
        /// <summary>
        /// The waiting steps, in the process's own version, that move on by themselves and have no sub-process still running
        /// (one that started none is ready at once: none is left to wait for), oldest first.
        /// </summary>
        Task<IReadOnlyList<Guid>> DueAsync();
    }

    public sealed class SubProcessSteps(
        IGenericRepository<WorkflowStep> stepRepository,
        IGenericRepository<WorkflowInstance> instanceRepository,
        IDesignVersions versions) : ISubProcessSteps
    {
        public async Task<IReadOnlyList<Guid>> DueAsync()
        {
            // The waiting rows are read once, then each version's design once, then the sub-processes still running once.
            var waiting = stepRepository
                .Where(s => s.Workflowstepactionid == null && s.Timerproblem == null && s.WorkflowInstance!.Status == InstanceStatus.Running)
                .Select(s => new
                {
                    s.Id,
                    s.Createdat,
                    s.Templateworkflowstepid,
                    Template = s.WorkflowInstance!.Templateworkflowid,
                    Version = s.WorkflowInstance.Templateworkflowversionid
                })
                .ToList();
            var ready = new List<(Guid Id, DateTime Opened)>();
            foreach (var group in waiting.GroupBy(w => (w.Template, w.Version)))
            {
                var design = (await versions.OfInstanceAsync(group.Key.Template, group.Key.Version))?.Template;
                if (design is null)
                    continue;
                var moving = design.TemplateWorkflowSteps
                    .Where(s => s.Subprocessesdoneactionid is not null && s.TemplateWorkflowRelations.Count > 0 && WorkflowStepTypes.Waits(s.Steptype))
                    .Select(s => s.Id)
                    .ToHashSet();
                ready.AddRange(group.Where(r => moving.Contains(r.Templateworkflowstepid)).Select(r => (r.Id, r.Createdat)));
            }
            if (ready.Count == 0)
                return [];
            var rows = ready.Select(r => (Guid?)r.Id).ToList();
            var stillWaiting = instanceRepository
                .Where(i => rows.Contains(i.Parentworkflowstepid) && i.Status == InstanceStatus.Running)
                .Select(i => i.Parentworkflowstepid!.Value)
                .Distinct()
                .ToHashSet();
            return ready.Where(r => !stillWaiting.Contains(r.Id)).OrderBy(r => r.Opened).Select(r => r.Id).ToList();
        }
    }
}
