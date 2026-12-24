using App.Application.Contracts.Persistence;
using App.Application.Features.Engine;
using App.Application.Features.Versions;
using App.Domain.Enums;
using App.Sdk;

namespace App.Application.Features.Assignments
{
    /// <summary>
    /// Who can act on task rows right now, as Home sees it (AssigneeResolver: the design's targets, the people added to
    /// the running step, everyone's delegates): for the news told when a task opens or closes, for a phone's badge and for
    /// process code (IFlowContext.WaitingSteps). Only rows that wait for someone count (the one open-task definition).
    /// </summary>
    public interface ITaskPeople
    {
        /// <summary>For each of these rows that waits for someone: the people who can act on it.</summary>
        Task<Dictionary<Guid, IReadOnlyList<Guid>>> OfAsync(IReadOnlyCollection<Guid> rowIds, DateTime now);

        /// <summary>How many tasks wait for the person (Home's "Waiting for me", without the rest of Home).</summary>
        Task<int> WaitingForAsync(Guid userId, DateTime now);

        /// <summary>
        /// The steps these processes wait on now (running ones only), each with who can act on it - as process code sees
        /// people (organization) - or why nobody can; oldest first. One read for the whole list (SDK 1.17, WaitingSteps).
        /// </summary>
        Task<IReadOnlyList<WaitingStep>> WaitingStepsAsync(IReadOnlyCollection<Guid> instanceIds, IOrganizationView organization, DateTime now);
    }

    public sealed class TaskPeople(
        IWorkflowStepRepository stepRepository,
        IWorkflowInstanceRepository instanceRepository,
        IAssigneeResolver assigneeResolver,
        IDesignVersions versions) : ITaskPeople
    {
        public async Task<Dictionary<Guid, IReadOnlyList<Guid>>> OfAsync(IReadOnlyCollection<Guid> rowIds, DateTime now)
        {
            var found = new Dictionary<Guid, IReadOnlyList<Guid>>();
            if (rowIds.Count == 0)
                return found;
            var rows = stepRepository.Where(r => rowIds.Contains(r.Id)).ToList();
            var instanceIds = rows.Select(r => r.Workflowinstanceid).Distinct().ToList();
            var instances = instanceRepository.Where(i => instanceIds.Contains(i.Id)).ToDictionary(i => i.Id);
            var assignees = await assigneeResolver.LoadAsync(now);
            foreach (var row in rows)
            {
                if (!instances.TryGetValue(row.Workflowinstanceid, out var instance)
                    || await versions.StepAsync(instance, row.Templateworkflowstepid) is not { } step
                    || !WorkflowStepTypes.IsOpenTask(row, step.Steptype))
                    continue;
                found[row.Id] = assignees.Resolve(step, instance.Initiatoruserid, row.Id).People.Select(p => p.User.Id).Distinct().ToList();
            }
            return found;
        }

        public async Task<int> WaitingForAsync(Guid userId, DateTime now)
        {
            var assignees = await assigneeResolver.LoadAsync(now);
            var count = 0;
            foreach (var row in await stepRepository.GetOpenStepsAsync())
                if (row.WorkflowInstance is { } instance && await versions.StepAsync(instance, row.Templateworkflowstepid) is { } step
                    && assignees.Resolve(step, instance.Initiatoruserid, row.Id).CanAct(userId))
                    count++;
            return count;
        }

        public async Task<IReadOnlyList<WaitingStep>> WaitingStepsAsync(IReadOnlyCollection<Guid> instanceIds, IOrganizationView organization, DateTime now)
        {
            var found = new List<WaitingStep>();
            var ids = instanceIds.Distinct().ToList();
            if (ids.Count == 0)
                return found;
            var instances = instanceRepository.Where(i => ids.Contains(i.Id) && i.Status == InstanceStatus.Running).ToDictionary(i => i.Id);
            if (instances.Count == 0)
                return found;
            var running = instances.Keys.ToList();
            var rows = stepRepository.Where(r => running.Contains(r.Workflowinstanceid) && r.Workflowstepactionid == null)
                .OrderBy(r => r.Createdat).ToList();
            var assignees = await assigneeResolver.LoadAsync(now);
            foreach (var row in rows)
            {
                var instance = instances[row.Workflowinstanceid];
                if (await versions.StepAsync(instance, row.Templateworkflowstepid) is not { } step || !WorkflowStepTypes.IsOpenTask(row, step.Steptype))
                    continue;
                var resolution = assignees.Resolve(step, instance.Initiatoruserid, row.Id);
                var people = resolution.People.Select(p => organization.FindPerson(p.User.Id)).OfType<PersonInfo>()
                    .DistinctBy(p => p.Id).ToList();
                found.Add(new WaitingStep(instance.Id, row.Id, step.Id, step.Name, row.Createdat, people, resolution.NobodyReason));
            }
            return found;
        }
    }
}
