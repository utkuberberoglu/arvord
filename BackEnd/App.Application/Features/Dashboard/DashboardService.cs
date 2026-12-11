using App.Application.Texts;
using App.Application.Features.Versions;
using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Dashboard.Dto;
using App.Application.Features.Engine;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Dashboard
{
    public class DashboardService(
        App.Application.Features.Access.ICurrentUser currentUser,
        IUserRepository userRepository,
        IWorkflowStepRepository workflowStepRepository,
        IWorkflowInstanceRepository workflowInstanceRepository,
        IAssigneeResolver assigneeResolver,
        IDelegationRepository delegationRepository,
        IDesignVersions versions,
        App.Application.Features.Projects.IProjectAccess projectAccess,
        App.Application.Features.Access.IPermissionResolver permissionResolver,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        App.Application.Features.Calendar.IWorkingTimes workingTimes) : IDashboardService
    {
        // How many rows "My processes" shows; "My tickets" the same.
        private const int MyInstancesShown = 10;

        public async Task<ServiceResult<DashboardDto>> GetForUserAsync(Guid? userId)
        {
            // A person's Home is theirs only (it lists what waits for them and what they started).
            userId ??= currentUser.UserId;
            if (userId is null)
                return ServiceResult<DashboardDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            if (userId != currentUser.UserId)
                return ServiceResult<DashboardDto>.Fail(Text.Of("dashboard.onlyOwnHome"), HttpStatusCode.Forbidden);

            var user = await userRepository.GetByIdAsync(userId.Value);
            if (user is null)
                return ServiceResult<DashboardDto>.Fail(Text.Of("dashboard.userNotFound"), HttpStatusCode.NotFound);

            var now = DateTime.UtcNow;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var assignees = await assigneeResolver.LoadAsync(now);
            var (pending, watching, currentStep) = await OpenStepsAsync(userId.Value, assignees, now);
            // My processes (user decision 2026-10-28): the ones waiting for them first, then the running ones, then the
            // ended ones, the newest first within each - sorted and cut in the database, only the rows shown are read.
            var waitingForMe = pending.Where(p => p.Row.WorkflowInstance!.Initiatoruserid == userId)
                .Select(p => p.Row.Workflowinstanceid)
                .ToHashSet();
            var mine = await workflowInstanceRepository.GetStartedByAsync(userId.Value, waitingForMe, MyInstancesShown);
            var counts = await workflowInstanceRepository.CountStartedByAsync(userId.Value, monthStart);
            var calendar = await CalendarForAsync(pending);

            var dto = new DashboardDto
            {
                PendingCount = pending.Count,
                RunningCount = counts.Running,
                CompletedThisMonthCount = counts.CompletedSince,
                PendingSteps = pending.Select(p => ToStep<PendingStepDto>(p.Row, p.Step, now, calendar)).ToList(),
                Watching = watching,
                MyInstances = mine.Select(i => ToMyInstance(i, currentStep.GetValueOrDefault(i.Id))).ToList(),
                Delegations = await DelegationsOfAsync(userId.Value, now, assignees)
            };
            (dto.MyTickets, dto.MyTicketCount) = await MyTicketsAsync(user);

            return ServiceResult<DashboardDto>.Success(dto);
        }

        // The unfinished tickets given to the person, in the projects they can still see (the due soonest first, then the
        // latest changed); sorted and cut in the database.
        private async Task<(List<MyTicketDto> Rows, int Count)> MyTicketsAsync(User user)
        {
            var me = user.Id;
            var open = ticketRepository.Where(t => t.Owneruserid == me && !t.Isdeleted && !t.Project!.Isdeleted
                && t.TicketStatus!.Category != App.Domain.Enums.TicketStatusCategory.Done);
            var projects = open.Select(t => t.Project!).Distinct().ToList();
            if (projects.Count == 0)
                return ([], 0);
            var grants = await permissionResolver.LoadAsync();
            var seen = projects.Where(p => projectAccess.RightsOf(grants, user, p).CanBrowse).Select(p => p.Id).ToList();
            open = open.Where(t => seen.Contains(t.Projectid));
            var rows = open.OrderBy(t => t.Duedate == null).ThenBy(t => t.Duedate).ThenByDescending(t => t.Updatedat ?? t.Createdat)
                .Take(MyInstancesShown)
                .Select(t => new
                {
                    t.Number, t.Title, t.Project!.Code, ProjectName = t.Project.Name, t.TicketType!.Kind, Status = t.TicketStatus!.Name,
                    t.TicketStatus.Category, t.Ticketpriorityid, Priority = t.TicketPriority!.Name, t.Duedate
                }).ToList();
            var levels = App.Application.Features.Projects.PriorityLevels.Of(await priorityRepository.GetAllAsync());
            return (rows.Select(t => new MyTicketDto
            {
                Key = App.Application.Features.Projects.TicketKeys.Of(t.Code, t.Number),
                Title = t.Title,
                ProjectName = t.ProjectName,
                Kind = t.Kind.ToString(),
                Status = t.Status,
                Category = t.Category.ToString(),
                Priority = t.Priority,
                PriorityLevel = App.Application.Features.Projects.PriorityLevels.LevelOf(levels, t.Ticketpriorityid),
                DueDate = t.Duedate?.ToString(App.Application.Features.Projects.TicketColumns.DayFormat, System.Globalization.CultureInfo.InvariantCulture)
            }).ToList(), open.Count());
        }

        public async Task<ServiceResult<List<PendingStepDto>>> WaitingAsync()
        {
            if (currentUser.UserId is not Guid userId)
                return ServiceResult<List<PendingStepDto>>.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            var now = DateTime.UtcNow;
            var (pending, _, _) = await OpenStepsAsync(userId, await assigneeResolver.LoadAsync(now), now);
            var calendar = await CalendarForAsync(pending);
            return ServiceResult<List<PendingStepDto>>.Success(pending.Select(p => ToStep<PendingStepDto>(p.Row, p.Step, now, calendar)).ToList());
        }

        // The business calendar, read only when a timer among the steps counts working time (StepTimer.NeedsCalendar).
        private async Task<App.Application.Features.Calendar.WorkingTime?> CalendarForAsync(IEnumerable<(WorkflowStep Row, TemplateWorkflowStep Step)> steps) =>
            steps.Any(s => StepTimer.NeedsCalendar(s.Step)) ? await workingTimes.CompanyAsync() : null;

        // Every open step as it touches the person: waiting on them - its assignee rule resolves to them (or to someone they
        // stand in for) right now -, or only watched by them ("You can watch"), each as the request's own version has it
        // (its assignee targets, watchers and name); and the open task of each process they started, from the same rows
        // (oldest first, so the newest stays).
        private async Task<(List<(WorkflowStep Row, TemplateWorkflowStep Step)> Pending, List<WatchedStepDto> Watching, Dictionary<Guid, string> CurrentStep)>
            OpenStepsAsync(Guid userId, Assignees assignees, DateTime now)
        {
            var pending = new List<(WorkflowStep Row, TemplateWorkflowStep Step)>();
            var watching = new List<WatchedStepDto>();
            var currentStep = new Dictionary<Guid, string>();
            foreach (var row in await workflowStepRepository.GetOpenStepsAsync())
            {
                if (row.WorkflowInstance is not { } instance || await versions.StepAsync(instance, row.Templateworkflowstepid) is not { } step)
                    continue;
                if (instance.Initiatoruserid == userId)
                    currentStep[instance.Id] = step.Name;
                var resolution = assignees.Resolve(step, instance.Initiatoruserid, row.Id);
                if (resolution.CanAct(userId))
                    pending.Add((row, step));
                else if (assignees.WatchersOf(step, instance.Initiatoruserid).Any(u => u.Id == userId))
                    watching.Add(ToWatchedStep(row, step, resolution, now, StepTimer.NeedsCalendar(step) ? await workingTimes.CompanyAsync() : null));
            }
            return (pending, watching, currentStep);
        }

        // The delegations running now that involve the user (the rules and the list are the Delegations screen's): the
        // user's own (Name: their delegates' list) and the ones whose list reaches them (Name: whose tasks).
        private async Task<List<DashboardDelegationDto>> DelegationsOfAsync(Guid userId, DateTime now, Assignees assignees)
        {
            var list = new List<DashboardDelegationDto>();
            foreach (var d in (await delegationRepository.GetActiveAsync()).Where(d => d.Startdate <= now && now < d.Enddate).OrderBy(d => d.Enddate))
            {
                var mine = d.Fromuserid == userId;
                if (!mine && !assignees.PeopleOf(d.Delegates).Any(u => u.Id == userId))
                    continue;
                var from = mine ? null : await userRepository.GetByIdAsync(d.Fromuserid);
                list.Add(new DashboardDelegationDto
                {
                    ActsForMe = mine,
                    Name = mine
                        ? string.Join(", ", d.Delegates.OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(assignees.LabelOf))
                        : from is null ? string.Empty : $"{from.Firstname} {from.Lastname}",
                    Until = d.Enddate
                });
            }
            return list;
        }

        // A waiting step as Home lists it (waiting for me, and watched).
        private static T ToStep<T>(WorkflowStep step, TemplateWorkflowStep design, DateTime now, App.Application.Features.Calendar.WorkingTime? calendar) where T : PendingStepDto, new()
        {
            var initiator = step.WorkflowInstance?.User;
            return new T
            {
                StepId = step.Id,
                InstanceId = step.Workflowinstanceid,
                RequestNumber = step.WorkflowInstance?.Requestnumber ?? 0,
                WorkflowName = step.TemplateWorkflowStep?.TemplateWorkflow?.Name ?? string.Empty,
                StepName = design.Name,
                InitiatorId = step.WorkflowInstance?.Initiatoruserid ?? Guid.Empty,
                InitiatorName = initiator is null ? string.Empty : $"{initiator.Firstname} {initiator.Lastname}",
                CreatedAt = step.Createdat,
                TimerAt = StepTimer.FiresAt(step, design, calendar),
                TimerAction = StepTimer.ActionName(design),
                TimerProblem = step.Timerproblem
            };
        }

        private static WatchedStepDto ToWatchedStep(WorkflowStep step, TemplateWorkflowStep design, AssigneeResolution resolution, DateTime now,
            App.Application.Features.Calendar.WorkingTime? calendar)
        {
            var watched = ToStep<WatchedStepDto>(step, design, now, calendar);
            watched.WaitingOn = resolution.People.Select(p => p.Label).ToList();
            watched.Problem = resolution.NobodyReason;
            return watched;
        }

        // The open task's name comes from the open rows Home reads anyway (GetOpenStepsAsync: the one definition of an
        // open task, running processes only), in the process's own version; an ended process has none.
        private static MyInstanceDto ToMyInstance(WorkflowInstance instance, string? currentStepName) => new()
        {
            InstanceId = instance.Id,
            RequestNumber = instance.Requestnumber,
            WorkflowName = instance.TemplateWorkflow?.Name ?? string.Empty,
            Status = instance.Status.ToString(),
            CurrentStepName = currentStepName,
            StartedAt = instance.Startedat,
            CompletedAt = instance.Completedat
        };
    }
}
