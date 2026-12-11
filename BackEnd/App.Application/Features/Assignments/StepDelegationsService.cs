using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Engine;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Versions;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Assignments
{
    // ---- What the "who can act" part of a waiting step gets (task page, Process monitor) ---------

    /// <summary>
    /// A waiting step: who can act on it now (the design's targets, the people it was delegated to, their delegates)
    /// and the list it was delegated to. CanChange: the viewer may change that list (they can act on it, or they are
    /// an administrator). Targets: what the list can take (people, positions, departments).
    /// </summary>
    public record StepDelegationsDto
    {
        public Guid StepId { get; set; }
        public string StepName { get; set; } = string.Empty;
        public bool IsWaiting { get; set; }
        public bool CanChange { get; set; }
        public List<StepPersonDto> People { get; set; } = new();
        /// <summary>Why nobody can act (null: someone can).</summary>
        public string? Problem { get; set; }
        /// <summary>Who the step was delegated to (the list; "–" left out).</summary>
        public List<FlowAssigneeDto> Delegates { get; set; } = new();
        public List<FlowAssigneeDto> Targets { get; set; } = new();
    }

    public record StepPersonDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? PositionName { get; set; }
        /// <summary>Acting as this person's delegate (null: not a delegate).</summary>
        public string? OnBehalfOf { get; set; }
        /// <summary>The step was delegated to them (its list, not one of the design's targets).</summary>
        public bool Delegated { get; set; }
    }

    /// <summary>The list the step is delegated to, whole (empty: to nobody).</summary>
    public record SetStepDelegationsRequest(List<AssigneeRequest>? Delegates);

    public interface IStepDelegationsService
    {
        Task<ServiceResult<StepDelegationsDto>> GetAsync(Guid stepId);
        Task<ServiceResult<StepDelegationsDto>> SetAsync(Guid stepId, SetStepDelegationsRequest request);
        /// <summary>Who each of these steps was delegated to (the steps with a list only), as StepDelegationsDto.Delegates.</summary>
        Task<Dictionary<Guid, List<FlowAssigneeDto>>> DelegatesOfAsync(IReadOnlyCollection<Guid> stepIds);
    }

    /// <summary>
    /// Delegating a waiting step at the moment (user decision 2026-10-04; a delegation, not an assignment: the
    /// assignment is the design's): the step holds a list (WorkflowSteps.DelegationAssignmentId; people, positions,
    /// departments, user decision 2026-10-07) whose people are ADDED - the design's targets still can act, and so
    /// can everyone's delegates. Whoever can act on the step, or an administrator, changes the list while it waits;
    /// after that it stays as the record of why they could act. Who can act is AssigneeResolver's, as everywhere.
    /// </summary>
    public class StepDelegationsService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IPermissionResolver permissionResolver,
        IWorkflowStepRepository stepRepository,
        IAssignmentRepository assignmentRepository,
        IAssignmentLists assignmentLists,
        IDesignVersions versions,
        IAssigneeResolver assigneeResolver,
        IRequestAccess requestAccess,
        ITaskPeople taskPeople,
        ITaskNews taskNews,
        IUnitOfWork unitOfWork) : IStepDelegationsService
    {
        // Who may read the step's process (the request read rule; administrators too) may see who can act on it.
        public async Task<ServiceResult<StepDelegationsDto>> GetAsync(Guid stepId)
        {
            var (row, step, problem) = await LoadAsync(stepId);
            if (problem is not null)
                return problem;
            if (!await requestAccess.CanReadAsync(row!.Workflowinstanceid))
                return Fail(Text.Of("common.cannotSeeProcess"), HttpStatusCode.Forbidden);
            return ServiceResult<StepDelegationsDto>.Success(await BuildAsync(row!, step!, row!.Delegationassignmentid));
        }

        public async Task<ServiceResult<StepDelegationsDto>> SetAsync(Guid stepId, SetStepDelegationsRequest request)
        {
            var (row, step, problem) = await ChangeableAsync(stepId);
            if (problem is not null)
                return problem;
            var before = (await taskPeople.OfAsync([stepId], DateTime.UtcNow)).GetValueOrDefault(stepId) ?? [];
            var tracked = (await stepRepository.GetByIdAsync(stepId))!;
            var (list, listProblem) = await assignmentLists.ReplaceAsync(await assignmentRepository.GetListAsync(tracked.Delegationassignmentid),
                request.Delegates, AssigneeTypes.People, Text.Of("delegations.stepTargets"));
            if (listProblem is not null)
                return Fail(listProblem);
            tracked.DelegationAssignment = list;
            if (list is null)
                tracked.Delegationassignmentid = null;
            await unitOfWork.SaveChangesAsync();
            // The people added hear that the task waits for them, the ones taken off that it no longer does.
            var after = (await taskPeople.OfAsync([stepId], DateTime.UtcNow)).GetValueOrDefault(stepId) ?? [];
            taskNews.Changed(stepId, before, after, currentUser.UserId ?? Guid.Empty);
            return ServiceResult<StepDelegationsDto>.Success(await BuildAsync(row!, step!, tracked.Delegationassignmentid));
        }

        public async Task<Dictionary<Guid, List<FlowAssigneeDto>>> DelegatesOfAsync(IReadOnlyCollection<Guid> stepIds)
        {
            var lists = stepRepository.Where(s => stepIds.Contains(s.Id) && s.Delegationassignmentid != null)
                .Select(s => new { s.Id, s.Delegationassignmentid })
                .ToList();
            var result = new Dictionary<Guid, List<FlowAssigneeDto>>();
            if (lists.Count == 0)
                return result;
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            foreach (var step in lists)
                result[step.Id] = DelegatesOf(await assignmentRepository.GetListAsync(step.Delegationassignmentid), assignees);
            return result;
        }

        // ---- Rules ---------------------------------------------------------------------------

        // The list a step was delegated to, as the screens show it: allowed first, then denied, in the order they were added.
        private static List<FlowAssigneeDto> DelegatesOf(Assignment? list, Assignees assignees) =>
            (list?.Assignees ?? []).OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(assignees.Target).ToList();

        private async Task<(WorkflowStep? Row, TemplateWorkflowStep? Step, ServiceResult<StepDelegationsDto>? Problem)> LoadAsync(Guid stepId)
        {
            var row = await stepRepository.GetTaskAsync(stepId);
            var instance = row?.WorkflowInstance;
            var step = instance is null ? null : await versions.StepAsync(instance, row!.Templateworkflowstepid);
            if (row is null || step is null)
                return (null, null, Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound));
            return (row, step, null);
        }

        // Only a waiting step changes, and only by someone who can act on it now or an administrator.
        private async Task<(WorkflowStep? Row, TemplateWorkflowStep? Step, ServiceResult<StepDelegationsDto>? Problem)> ChangeableAsync(Guid stepId)
        {
            var (row, step, problem) = await LoadAsync(stepId);
            if (problem is not null)
                return (null, null, problem);
            if (!IsWaiting(row!, step!))
                return (null, null, Fail(Text.Of("delegations.stepDone")));
            if (!await CanChangeAsync(row!, step!))
                return (null, null, Fail(Text.Of("delegations.stepNotYours"), HttpStatusCode.Forbidden));
            return (row, step, null);
        }

        private static bool IsWaiting(WorkflowStep row, TemplateWorkflowStep step) =>
            row.WorkflowInstance?.Status == InstanceStatus.Running && WorkflowStepTypes.IsOpenTask(row, step.Steptype);

        private async Task<bool> CanChangeAsync(WorkflowStep row, TemplateWorkflowStep step)
        {
            if (currentUser.UserId is not Guid viewer || await userRepository.GetByIdAsync(viewer) is not { Isdeleted: false } user)
                return false;
            if ((await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin))
                return true;
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            return assignees.Resolve(step, row.WorkflowInstance!.Initiatoruserid, row.Id).CanAct(viewer);
        }

        // listId: the step's delegation list now (the row was read before a change).
        private async Task<StepDelegationsDto> BuildAsync(WorkflowStep row, TemplateWorkflowStep step, Guid? listId)
        {
            var waiting = IsWaiting(row, step);
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            var resolution = waiting ? assignees.Resolve(step, row.WorkflowInstance!.Initiatoruserid, row.Id) : AssigneeResolution.NotNeeded;
            var list = await assignmentRepository.GetListAsync(listId);
            return new StepDelegationsDto
            {
                StepId = row.Id,
                StepName = step.Name,
                IsWaiting = waiting,
                CanChange = waiting && await CanChangeAsync(row, step),
                People = resolution.People.Select(p => new StepPersonDto
                {
                    UserId = p.User.Id,
                    Name = FullName(p.User),
                    PositionName = p.Position?.Name,
                    OnBehalfOf = p.OnBehalfOf is null ? null : FullName(p.OnBehalfOf),
                    Delegated = p.Delegated
                }).ToList(),
                Problem = waiting ? resolution.Problem : null,
                Delegates = DelegatesOf(list, assignees),
                Targets = waiting
                    ? assignees.Choices(await userRepository.GetAllAsync(), await positionRepository.GetAllAsync(),
                        await departmentRepository.GetAllAsync(), AssigneeTypes.People)
                    : []
            };
        }

        private static string FullName(User user) => $"{user.Firstname} {user.Lastname}";

        private static ServiceResult<StepDelegationsDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<StepDelegationsDto>.Fail(message, status);
    }
}
