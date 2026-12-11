using App.Application.Texts;
using App.Application.Features.Versions;
using App.Domain.Enums;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Processes;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.InstanceFlow
{
    public class InstanceFlowService(
        IWorkflowInstanceRepository workflowInstanceRepository,
        IDesignVersions versions,
        IAssigneeResolver assigneeResolver,
        IProcessCatalog catalog,
        ICurrentUser currentUser,
        IRequestAccess access,
        IProcessFamily family,
        App.Application.Features.Projects.IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IGenericRepository<ProjectTicket> ticketRepository,
        App.Application.Features.Calendar.IWorkingTimes workingTimes) : IInstanceFlowService
    {
        private const string StateNotReached = "NotReached";
        internal const string StatePending = "Pending";
        private const string StateCompleted = "Completed";
        private const string StateStopped = "Stopped";

        public async Task<ServiceResult<InstanceFlowDto>> GetAsync(Guid? instanceId)
        {
            if (instanceId is null)
                return ServiceResult<InstanceFlowDto>.Fail("Instance id is required", HttpStatusCode.BadRequest);

            var instance = await workflowInstanceRepository.GetFlowAsync(instanceId.Value);
            if (instance is null)
                return ServiceResult<InstanceFlowDto>.Fail("WorkflowInstance not found", HttpStatusCode.NotFound);
            if (!await access.CanReadAsync(instance.Id))
                return ServiceResult<InstanceFlowDto>.Fail(Text.Of("common.cannotSeeProcess"), HttpStatusCode.Forbidden);

            // The request's own design: the version it started on (or the live one before versions).
            var run = await versions.OfInstanceAsync(instance.Templateworkflowid, instance.Templateworkflowversionid);
            var steps = run?.Template.TemplateWorkflowSteps.ToList() ?? [];
            var transitions = steps.SelectMany(s => s.TemplateWorkflowTransitionFromSteps).ToList();
            var actionNames = steps.SelectMany(s => s.TemplateWorkflowStepActions).ToDictionary(a => a.Id, a => a.Actionname);
            var now = DateTime.UtcNow;
            var assignees = await assigneeResolver.LoadAsync(now);
            // The business calendar, read only when a step's timer counts working time.
            var calendar = steps.Any(StepTimer.NeedsCalendar) ? await workingTimes.CompanyAsync() : null;

            var nodes = steps
                .OrderBy(t => t.Sortorder)
                .Select(t => ToNode(t, instance, now, assignees, currentUser.UserId, calendar))
                .ToList();

            // A path was taken when a row of this instance was opened by it (recorded, not guessed).
            var taken = instance.WorkflowSteps
                .Where(s => s.Templateworkflowtransitionid is not null)
                .Select(s => s.Templateworkflowtransitionid!.Value)
                .ToHashSet();
            var edges = transitions
                .Select(t => ToEdge(t, taken, actionNames))
                .ToList();

            // The processes it started and that started it; on the drawing, a step's sub-processes: how many of its rows in
            // this process started, how many of them have finished (the family's own reading, nothing counted twice).
            var relatives = await family.OfAsync(instance);
            var stepOfRow = instance.WorkflowSteps.ToDictionary(r => r.Id, r => r.Templateworkflowstepid);
            foreach (var node in nodes)
            {
                var started = relatives.SubProcesses.Where(s => s.StepId is Guid row && stepOfRow.GetValueOrDefault(row) == node.TemplateStepId).ToList();
                node.SubProcessesStarted = started.Count;
                node.SubProcessesFinished = started.Count(s => s.Status != nameof(InstanceStatus.Running));
            }

            var initiator = instance.User;
            var dto = new InstanceFlowDto
            {
                InstanceId = instance.Id,
                TemplateId = instance.Templateworkflowid,
                RequestNumber = instance.Requestnumber,
                Version = run?.Label,
                WorkflowName = instance.TemplateWorkflow?.Name ?? string.Empty,
                Status = instance.Status.ToString(),
                InitiatorId = instance.Initiatoruserid,
                InitiatorName = initiator is null ? string.Empty : $"{initiator.Firstname} {initiator.Lastname}",
                StartedAt = instance.Startedat,
                CompletedAt = instance.Completedat,
                // Parallel branches can wait on several steps at once.
                CurrentStepName = nodes.Any(n => n.State is StatePending)
                    ? string.Join(", ", nodes.Where(n => n.State is StatePending).Select(n => n.Name))
                    : null,
                Nodes = nodes,
                Edges = edges,
                History = HistoryOf(instance, steps, transitions, actionNames, family.WaitOf),
                Family = relatives,
                Ticket = await TicketOfAsync(instance.Projectticketid)
            };

            return ServiceResult<InstanceFlowDto>.Success(dto);
        }

        // The ticket it was started from, shown only to someone who can see its project.
        private async Task<FlowTicketDto?> TicketOfAsync(Guid? ticketId)
        {
            if (ticketId is not Guid id || await projectAccess.CallerAsync() is not { } viewer)
                return null;
            var ticket = ticketRepository.Where(t => t.Id == id && !t.Isdeleted && !t.Project!.Isdeleted)
                .Select(t => new { t.Number, t.Title, t.Project }).FirstOrDefault();
            if (ticket is null || !projectAccess.RightsOf(await permissionResolver.LoadAsync(), viewer, ticket.Project!).CanBrowse)
                return null;
            return new FlowTicketDto { Key = App.Application.Features.Projects.TicketKeys.Of(ticket.Project!.Code, ticket.Number), Title = ticket.Title };
        }

        public async Task<ServiceResult<InstanceFlowDto>> GetByNumberAsync(long requestNumber)
        {
            var instanceId = await workflowInstanceRepository.FindIdByNumberAsync(requestNumber);
            return instanceId is null
                ? ServiceResult<InstanceFlowDto>.Fail(Text.Of("processes.noProcessNumber", new { number = requestNumber }), HttpStatusCode.NotFound)
                : await GetAsync(instanceId);
        }

        private FlowNodeDto ToNode(TemplateWorkflowStep templateStep, WorkflowInstance instance, DateTime now, Assignees assignees, Guid? viewer,
            App.Application.Features.Calendar.WorkingTime? calendar)
        {
            var node = BuildNode(templateStep, instance, now, calendar);
            node.HasEnterCode = catalog.HasStepCode(templateStep.Id, exit: false);
            node.HasExitCode = catalog.HasStepCode(templateStep.Id, exit: true);
            node.Assignees = Assignees.TargetsOf(templateStep).Select(t => assignees.Target(t)).ToList();
            node.Watchers = templateStep.Watchers.Select(t => assignees.Target(t)).ToList();
            node.Actions = DesignFlow.ActionsOf(templateStep, catalog.HasActionCode); // its code: the card's ⚡ counts it too
            if (node.State != StateCompleted)
            {
                var resolution = assignees.Resolve(templateStep, instance.Initiatoruserid, node.StepId);
                node.ApproverProblem = resolution.Problem;
                // The same rule the task page uses (TaskDto.CanAct): an open step the viewer may act on.
                node.CanAct = node.State is StatePending && node.StepId is not null && viewer is Guid userId && resolution.CanAct(userId);
                node.Approvers = resolution.People.Select(a => new FlowApproverDto
                {
                    UserId = a.User.Id,
                    Name = FullName(a.User),
                    PositionName = a.Position?.Name,
                    Email = a.User.Email,
                    OnBehalfOf = a.OnBehalfOf is null ? null : FullName(a.OnBehalfOf),
                    Delegated = a.Delegated
                }).ToList();
            }
            return node;
        }

        private static FlowNodeDto BuildNode(TemplateWorkflowStep templateStep, WorkflowInstance instance, DateTime now,
            App.Application.Features.Calendar.WorkingTime? calendar)
        {
            // A template step may have several rows (loops, parallel branches): an open task wins,
            // otherwise the latest row counts.
            var rows = instance.WorkflowSteps.Where(s => s.Templateworkflowstepid == templateStep.Id).ToList();
            var step = rows.Where(s => WorkflowStepTypes.IsOpenTask(s, templateStep.Steptype)).OrderByDescending(s => s.Createdat).FirstOrDefault()
                ?? rows.OrderByDescending(s => s.Createdat).FirstOrDefault();
            var waits = step is not null && WorkflowStepTypes.IsTask(templateStep.Steptype, step.Templateworkflowtransitionid);

            var node = new FlowNodeDto
            {
                TemplateStepId = templateStep.Id,
                Name = templateStep.Name,
                StepType = templateStep.Steptype,
                SortOrder = templateStep.Sortorder,
                State = StateNotReached
            };

            if (step is null)
                return node;

            var action = step.WorkflowStepAction;

            node.StepId = step.Id;
            node.OpenedAt = step.Createdat;
            node.TimerAt = StepTimer.FiresAt(step, templateStep, calendar);
            node.TimerAction = StepTimer.ActionName(templateStep);
            node.TimerProblem = step.Timerproblem;

            if (action is not null)
            {
                node.State = StateCompleted;
                node.ActionName = action.TemplateWorkflowStepAction?.Actionname;
                node.ActedById = action.Actorid;
                node.ActedByName = StepTimer.ActorName(action);
                node.ActedAt = action.Createdat;
            }
            else if (waits && instance.Status == InstanceStatus.Running)
            {
                node.State = StatePending;
            }
            else
            {
                // The process's start record only records that it started.
                node.State = waits ? StateNotReached : StateCompleted;
            }

            return node;
        }

        // Every start and task row: the done ones in the order they
        // were done, then the ones that still wait (or stopped waiting when the process ended) in the order they opened -
        // what happened, then what waits now (user, 2026-11-15: the rows one call opens share its time, and ordering
        // them all by opening put a waiting step above the step that opened it). Ties: opened, then the design's order.
        // waitOf: why a waiting row takes no action yet (IProcessFamily.WaitOf).
        private static List<FlowHistoryDto> HistoryOf(WorkflowInstance instance, List<TemplateWorkflowStep> steps,
            List<TemplateWorkflowTransition> transitions, IReadOnlyDictionary<Guid, string> actionNames, Func<Guid, string?> waitOf)
        {
            var byId = steps.ToDictionary(s => s.Id);
            var paths = transitions.ToDictionary(t => t.Id);
            return instance.WorkflowSteps
                .Where(r => byId.ContainsKey(r.Templateworkflowstepid))
                .Select(r => (Row: r, Done: r.WorkflowStepAction is not null || !WorkflowStepTypes.IsTask(byId[r.Templateworkflowstepid].Steptype, r.Templateworkflowtransitionid)))
                .OrderBy(x => x.Done ? 0 : 1)
                .ThenBy(x => x.Done ? x.Row.WorkflowStepAction?.Createdat ?? x.Row.Createdat : x.Row.Createdat)
                .ThenBy(x => x.Row.Createdat)
                .ThenBy(x => byId[x.Row.Templateworkflowstepid].Sortorder)
                .Select(x => x.Row)
                .Select(r =>
                {
                    var step = byId[r.Templateworkflowstepid];
                    var action = r.WorkflowStepAction;
                    var path = r.Templateworkflowtransitionid is Guid pathId ? paths.GetValueOrDefault(pathId) : null;
                    var waits = WorkflowStepTypes.IsTask(step.Steptype, r.Templateworkflowtransitionid);
                    var pending = action is null && waits && instance.Status == InstanceStatus.Running;
                    return new FlowHistoryDto
                    {
                        StepId = r.Id,
                        TemplateStepId = step.Id,
                        Name = step.Name,
                        StepType = step.Steptype,
                        State = action is not null || !waits ? StateCompleted : pending ? StatePending : StateStopped,
                        OpenedAt = r.Createdat,
                        CameFromStep = path is null ? null : byId.GetValueOrDefault(path.Fromstepid)?.Name,
                        CameFromAction = path?.Templateworkflowstepactionid is Guid actionId ? actionNames.GetValueOrDefault(actionId) : null,
                        ActionName = action?.TemplateWorkflowStepAction?.Actionname,
                        ActedById = action?.Actorid,
                        ActedByName = action is null ? null : StepTimer.ActorName(action),
                        ActorType = action?.Actor?.Actortype.ToString(),
                        ActedAt = action?.Createdat,
                        WaitsFor = pending ? waitOf(r.Id) : null
                    };
                })
                .ToList();
        }

        private FlowEdgeDto ToEdge(TemplateWorkflowTransition transition, IReadOnlySet<Guid> taken, IReadOnlyDictionary<Guid, string> actionNames) => new()
        {
            TransitionId = transition.Id,
            FromStepId = transition.Fromstepid,
            ToStepId = transition.Tostepid,
            ActionName = transition.Templateworkflowstepactionid is Guid actionId ? actionNames.GetValueOrDefault(actionId) : null,
            ActionId = transition.Templateworkflowstepactionid,
            // A condition is process code tied to the path's GUID (README decision 2).
            HasCondition = catalog.HasCondition(transition.Id),
            Traversed = taken.Contains(transition.Id)
        };

        private static string FullName(User user) => $"{user.Firstname} {user.Lastname}";

    }
}
