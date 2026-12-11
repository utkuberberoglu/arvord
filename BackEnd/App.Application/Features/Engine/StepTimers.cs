using App.Application.Contracts.Persistence;
using App.Application.Features.Versions;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// The step timers' side of the database (user decision 2026-10-07): which waiting steps are due, and writing why a
    /// timer could not take its action. The timer runner (WebApp.API) asks for the due steps every interval and lets the
    /// engine take each one (IWorkflowEngine.TimerActAsync), every step in its own scope.
    /// </summary>
    public interface IStepTimers
    {
        /// <summary>The waiting steps whose timer is due at now (StepTimer.FiresAt), oldest first.</summary>
        Task<IReadOnlyList<Guid>> DueAsync(DateTime now);

        /// <summary>The timer could not act (why, for people); it does not try again and the step waits for a person.</summary>
        Task RecordProblemAsync(Guid stepId, string problem);
    }

    public class StepTimers(
        IGenericRepository<WorkflowStep> stepRepository,
        IDesignVersions versions,
        IUnitOfWork unitOfWork,
        Calendar.IWorkingTimes workingTimes) : IStepTimers
    {
        private const int ProblemLength = 400; // WorkflowSteps.TimerProblem

        public async Task<IReadOnlyList<Guid>> DueAsync(DateTime now)
        {
            // When a timer fires is not stored: the row's opening plus the minutes of the step in the process's own
            // version (on the clock, or in the business calendar's working time). The waiting rows are read once, then each
            // version's design once, the calendar once if a timer counts working time.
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
            var due = new List<(Guid Id, DateTime At)>();
            foreach (var group in waiting.GroupBy(w => (w.Template, w.Version)))
            {
                var design = (await versions.OfInstanceAsync(group.Key.Template, group.Key.Version))?.Template;
                if (design is null)
                    continue;
                var steps = design.TemplateWorkflowSteps.Where(s => s.Timerminutes is not null).ToDictionary(s => s.Id);
                foreach (var row in group)
                {
                    if (!steps.TryGetValue(row.Templateworkflowstepid, out var step) || !WorkflowStepTypes.Waits(step.Steptype))
                        continue;
                    var calendar = StepTimer.NeedsCalendar(step) ? await workingTimes.CompanyAsync() : null;
                    var at = StepTimer.FiresAt(new WorkflowStep { Createdat = row.Createdat }, step, calendar);
                    if (at is DateTime fires && fires <= now)
                        due.Add((row.Id, fires));
                }
            }
            return due.OrderBy(d => d.At).Select(d => d.Id).ToList();
        }

        public async Task RecordProblemAsync(Guid stepId, string problem)
        {
            if (await stepRepository.GetByIdAsync(stepId) is not { Workflowstepactionid: null } row)
                return;
            row.Timerproblem = problem.Length > ProblemLength ? problem[..(ProblemLength - 1)] + "…" : problem;
            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (ConcurrentChangeException)
            {
                // Someone acted on it meanwhile: there is nothing to record.
            }
        }
    }
}
