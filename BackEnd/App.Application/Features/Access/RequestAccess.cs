using App.Domain.Entities;
using App.Application.Features.Versions;
using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Domain.Enums;

namespace App.Application.Features.Access
{
    /// <summary>
    /// The one place that answers "may this person read this request" (its flow, its task pages, its values).
    /// The rule rests on stored facts so it does not change when the organization does: the person who
    /// started it, everyone who acted on one of its steps, whoever can act on one of its open tasks now, the watchers
    /// of a step it has reached, everyone above one of them in the management chain (all the way up), and administrators.
    /// Someone who was only assigned once and never acted does not see a finished request.
    /// </summary>
    public interface IRequestAccess
    {
        Task<bool> CanReadAsync(Guid instanceId);
    }

    public class RequestAccess(
        ICurrentUser currentUser,
        IWorkflowInstanceRepository instanceRepository,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        IAssigneeResolver assigneeResolver,
        IDesignVersions versions) : IRequestAccess
    {
        public async Task<bool> CanReadAsync(Guid instanceId)
        {
            if (currentUser.UserId is not Guid userId)
                return false;

            var instance = await instanceRepository.GetReadersAsync(instanceId);
            if (instance is null)
                return false;

            // Cheapest first: stored facts, then administrators, then the assignment rule.
            var participants = new HashSet<Guid> { instance.Initiatoruserid };
            participants.UnionWith(instance.WorkflowSteps.Select(s => s.WorkflowStepAction?.Actorid).OfType<Guid>());
            if (participants.Contains(userId))
                return true;

            var user = await userRepository.GetByIdAsync(userId);
            if (user is not null && (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin))
                return true;

            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            if (instance.Status == InstanceStatus.Running)
            {
                // An open task's people as the request's own version has them: they take part too.
                foreach (var row in instance.WorkflowSteps)
                    if (await versions.StepAsync(instance, row.Templateworkflowstepid) is { } step && WorkflowStepTypes.IsOpenTask(row, step.Steptype))
                    {
                        var resolution = assignees.Resolve(step, instance.Initiatoruserid, row.Id);
                        if (resolution.CanAct(userId))
                            return true;
                        participants.UnionWith(resolution.People.Select(p => p.User.Id));
                    }
            }
            // The watchers of a step the process has reached (user decision 2026-10-07): they keep seeing it after the step.
            foreach (var templateStepId in instance.WorkflowSteps.Select(r => r.Templateworkflowstepid).Distinct())
                if (await versions.StepAsync(instance, templateStepId) is { } reached
                    && assignees.WatchersOf(reached, instance.Initiatoruserid).Any(u => u.Id == userId))
                    return true;
            // Everyone above a participant in the management chain (user decision 2026-10-04).
            return assignees.IsAbove(userId, participants);
        }
    }
}
