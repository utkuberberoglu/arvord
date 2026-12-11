using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// The scheduled starts' side of the database (user decision 2026-10-07): which are due, and writing why one could
    /// not start. The timer runner (WebApp.API) asks every interval and lets the engine start each due one
    /// (IWorkflowEngine.ScheduledStartAsync), every schedule in its own scope.
    /// </summary>
    public interface IStartSchedules
    {
        /// <summary>The schedules due at now, of processes taking new requests (Active); oldest run first.</summary>
        Task<IReadOnlyList<Guid>> DueAsync(DateTime now);

        /// <summary>When each schedule last started a process (its actor's last action, UTC); missing: never.</summary>
        Task<IReadOnlyDictionary<Guid, DateTime>> LastRunsAsync(IReadOnlyCollection<Guid> scheduleIds);

        /// <summary>The schedule could not start (why, for people); it stops until someone tries it again.</summary>
        Task RecordProblemAsync(Guid scheduleId, string problem);
    }

    public class StartSchedules(
        IGenericRepository<TemplateWorkflowSchedule> scheduleRepository,
        IWorkflowStepActionRepository actionRepository,
        IUnitOfWork unitOfWork,
        Calendar.IWorkingTimes workingTimes) : IStartSchedules
    {
        private const int ProblemLength = 400; // TemplateWorkflowSchedules.Problem

        public async Task<IReadOnlyList<Guid>> DueAsync(DateTime now)
        {
            var schedules = scheduleRepository
                .Where(s => s.Problem == null
                    && s.TemplateWorkflowStepAction!.TemplateWorkflowStep!.TemplateWorkflow!.Status == TemplateStatus.Active)
                .ToList();
            if (schedules.Count == 0)
                return [];
            var last = await LastRunsAsync(schedules.Select(s => s.Id).ToList());
            // Their times are on the business calendar's clock, and its days off move or skip a run.
            var calendar = await workingTimes.CompanyAsync();
            return schedules
                .Where(s => StartSchedule.IsDue(s, calendar, last.TryGetValue(s.Id, out var at) ? at : null, now))
                .OrderBy(s => StartSchedule.LatestDue(s, calendar, now))
                .Select(s => s.Id)
                .ToList();
        }

        public Task<IReadOnlyDictionary<Guid, DateTime>> LastRunsAsync(IReadOnlyCollection<Guid> scheduleIds)
        {
            IReadOnlyDictionary<Guid, DateTime> last = scheduleIds.Count == 0
                ? new Dictionary<Guid, DateTime>()
                : actionRepository.Where(a => scheduleIds.Contains(a.Actorid))
                    .GroupBy(a => a.Actorid)
                    .Select(g => new { g.Key, At = g.Max(a => a.Createdat) })
                    .ToList()
                    .ToDictionary(x => x.Key, x => DateTime.SpecifyKind(x.At, DateTimeKind.Utc));
            return Task.FromResult(last);
        }

        public async Task RecordProblemAsync(Guid scheduleId, string problem)
        {
            if (await scheduleRepository.GetByIdAsync(scheduleId) is not { } schedule)
                return;
            schedule.Problem = problem.Length > ProblemLength ? problem[..(ProblemLength - 1)] + "…" : problem;
            await unitOfWork.SaveChangesAsync();
        }
    }
}
