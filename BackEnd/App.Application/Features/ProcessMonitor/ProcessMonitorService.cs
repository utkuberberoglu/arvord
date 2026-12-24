using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.ProcessStart;
using App.Application.Features.Versions;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.ProcessMonitor
{
    // ---- What the administrators' Process monitor gets ------------------------------------------

    /// <summary>
    /// The processes an administrator follows, newest first, at most Take of them, for one View: by status
    /// (All, Running, Completed, Cancelled) or by trouble among the running ones (Stuck: an open step nobody
    /// can act on; Overdue). Total is how many the view has; the counts are each view's.
    /// </summary>
    public record ProcessMonitorDto
    {
        public string View { get; set; } = ViewAll;
        public int Take { get; set; } = DefaultTake;
        /// <summary>The counts the person may choose from (Takes), so the page offers exactly these.</summary>
        public List<int> TakeOptions { get; set; } = Takes.ToList();
        public int Total { get; set; }
        public int AllCount { get; set; }
        public int RunningCount { get; set; }
        public int StuckCount { get; set; }
        public int CompletedCount { get; set; }
        public int CancelledCount { get; set; }
        public List<MonitoredProcessDto> Processes { get; set; } = new();

        public const string ViewAll = "All";
        public const string ViewRunning = "Running";
        public const string ViewStuck = "Stuck";
        public const string ViewCompleted = "Completed";
        public const string ViewCancelled = "Cancelled";
        public static readonly string[] Views = [ViewAll, ViewRunning, ViewStuck, ViewCompleted, ViewCancelled];

        /// <summary>The filters in use (null: none): one process, and a person's name.</summary>
        public Guid? ProcessId { get; set; }
        public string? Person { get; set; }
        /// <summary>The processes the filter may choose (every process, by name).</summary>
        public List<MonitorProcessOptionDto> ProcessOptions { get; set; } = new();

        /// <summary>How many the page may show at once (the person chooses).</summary>
        public static readonly int[] Takes = [100, 500, 1000];
        public const int DefaultTake = 100;
    }

    public record MonitorProcessOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// What to show: View (All, Running, Stuck, Completed, Cancelled), at most Take, of one process
    /// (ProcessId) and/or for one person (Person: part of a name - who started it, or, while it runs, who it
    /// waits on). Unknown values fall back to the defaults.
    /// </summary>
    public record ProcessMonitorQuery(string? View, int? Take, Guid? ProcessId, string? Person);

    /// <summary>A process's own page: its list, as the Process monitor's (view, count, person).</summary>
    public record ProcessPageQuery(string? View, int? Take, string? Person);

    /// <summary>
    /// A process's page (the menu's Processes group): whether the caller may start it, and the processes of it
    /// they see - the ones they or the people under them in the management chain started or took part in (all
    /// of them for administrators). The list is the same as the Process monitor's.
    /// </summary>
    public record ProcessPageDto
    {
        public Guid ProcessId { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool CanStart { get; set; }
        public ProcessMonitorDto List { get; set; } = new();
    }

    /// <summary>
    /// The phone's Records tab (user decision 2026-10-29): per process, how many of its processes the caller sees - the
    /// process page's rule - run now and have completed, so a row says what it opens on ("1 running · 11 completed").
    /// A process with none of either is left out.
    /// </summary>
    public record ProcessesOverviewDto
    {
        public List<ProcessCountsDto> Processes { get; set; } = new();
    }

    public record ProcessCountsDto
    {
        public Guid ProcessId { get; set; }
        public int Running { get; set; }
        public int Completed { get; set; }
    }

    public record MonitoredProcessDto
    {
        public Guid InstanceId { get; set; }
        public long RequestNumber { get; set; }
        public string ProcessName { get; set; } = string.Empty;
        /// <summary>"v2" (null: started before versions).</summary>
        public string? Version { get; set; }
        /// <summary>Running, Completed or Cancelled.</summary>
        public string Status { get; set; } = string.Empty;
        public string StartedBy { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        /// <summary>When it finished (completed or cancelled); null while running.</summary>
        public DateTime? CompletedAt { get; set; }
        public bool IsStuck { get; set; }
        /// <summary>The steps a running process waits on (parallel branches: several); empty once finished.</summary>
        public List<MonitoredStepDto> Waiting { get; set; } = new();
    }

    public record MonitoredStepDto
    {
        /// <summary>The running step (WorkflowSteps Id): delegating it is there (StepDelegations).</summary>
        public Guid StepId { get; set; }
        public string StepName { get; set; } = string.Empty;
        public DateTime Since { get; set; }
        /// <summary>When the step's timer takes its action by itself (null: no timer, or it already tried).</summary>
        public DateTime? TimerAt { get; set; }
        /// <summary>The action the timer takes ("Approve").</summary>
        public string? TimerAction { get; set; }
        /// <summary>The timer tried and could not (why); the step waits for a person.</summary>
        public string? TimerProblem { get; set; }
        /// <summary>Who can act now ("Ayse Kaya", "Ali Yilmaz (for Ayse Kaya)").</summary>
        public List<string> People { get; set; } = new();
        /// <summary>Why nobody can act (null: someone can).</summary>
        public string? Problem { get; set; }
    }

    public interface IProcessMonitorService
    {
        Task<ServiceResult<ProcessMonitorDto>> GetAsync(ProcessMonitorQuery query);
        Task<ServiceResult<ProcessPageDto>> GetPageAsync(Guid processId, ProcessPageQuery query);
        Task<ServiceResult<ProcessesOverviewDto>> GetOverviewAsync();
        Task<ServiceResult<ProcessMonitorDto>> CancelAsync(Guid instanceId, ProcessMonitorQuery query);
    }

    /// <summary>
    /// The administrators' Process monitor (the controller asks for the admin permission). Who waits on a step is
    /// the one assignment rule (AssigneeResolver) on the process's own version; nothing is stored. Stuck and
    /// Overdue are worked out over every running process (their counts are always shown); the other views
    /// read the newest processes of that status. Cancelling is the engine's.
    /// </summary>
    public class ProcessMonitorService(
        IWorkflowInstanceRepository instanceRepository,
        ITemplateWorkflowRepository templateRepository,
        IUserRepository userRepository,
        IDesignVersions versions,
        IAssigneeResolver assigneeResolver,
        IWorkflowEngine engine,
        ICurrentUser currentUser,
        IPermissionResolver permissionResolver,
        IStartAccess startAccess,
        IProcessStartService processStart,
        App.Application.Features.Calendar.IWorkingTimes workingTimes) : IProcessMonitorService
    {
        private static readonly InstanceStatus[] Finished = [InstanceStatus.Completed, InstanceStatus.Cancelled];

        public Task<ServiceResult<ProcessMonitorDto>> GetAsync(ProcessMonitorQuery query) => ListAsync(query, participants: null);

        public async Task<ServiceResult<ProcessPageDto>> GetPageAsync(Guid processId, ProcessPageQuery query)
        {
            if (await templateRepository.GetByIdAsync(processId) is not { Isdeleted: false } process)
                return ServiceResult<ProcessPageDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (currentUser.UserId is not Guid userId || await userRepository.GetByIdAsync(userId) is not { Isdeleted: false } user)
                return ServiceResult<ProcessPageDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var canStart = await startAccess.CanStartAsync(processId, userId) && await processStart.IsStartableAsync(processId);
            // The page is for whoever may start the process; administrators see every process (user decision
            // 2026-10-05). Its list: everything for administrators, else their own and their team's (management chain).
            var isAdmin = (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin);
            if (!canStart && !isAdmin)
                return ServiceResult<ProcessPageDto>.Fail(Text.Of("processMonitor.cannotStart"), HttpStatusCode.Forbidden);
            var team = await SeenThroughAsync(user, isAdmin);

            var list = await ListAsync(new ProcessMonitorQuery(query.View, query.Take, processId, query.Person), team);
            if (list.IsFail)
                return ServiceResult<ProcessPageDto>.Fail(list.ErrorMessage!, list.Status);
            return ServiceResult<ProcessPageDto>.Success(new ProcessPageDto
            {
                ProcessId = process.Id,
                Name = process.Name,
                CanStart = canStart,
                List = list.Data!
            });
        }

        public async Task<ServiceResult<ProcessesOverviewDto>> GetOverviewAsync()
        {
            if (currentUser.UserId is not Guid userId || await userRepository.GetByIdAsync(userId) is not { Isdeleted: false } user)
                return ServiceResult<ProcessesOverviewDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var team = await SeenThroughAsync(user, (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin));
            var now = DateTime.UtcNow;
            var assignees = await assigneeResolver.LoadAsync(now);

            // Running: every running one, as the page counts them; completed: one count per process in the database.
            var running = new Dictionary<Guid, int>();
            foreach (var instance in await instanceRepository.GetRunningAsync())
            {
                var canAct = team is null ? [] : (await ToDtoAsync(instance, assignees, now)).CanAct;
                if (TakesPart(instance, canAct, team))
                    running[instance.Templateworkflowid] = running.GetValueOrDefault(instance.Templateworkflowid) + 1;
            }
            var completed = await instanceRepository.CountFinishedByProcessAsync(InstanceStatus.Completed, team?.ToList());
            return ServiceResult<ProcessesOverviewDto>.Success(new ProcessesOverviewDto
            {
                Processes = running.Keys.Union(completed.Keys)
                    .Select(id => new ProcessCountsDto { ProcessId = id, Running = running.GetValueOrDefault(id), Completed = completed.GetValueOrDefault(id) })
                    .ToList()
            });
        }

        // Whose processes a person sees on a process's page and in its numbers: everyone's for an administrator (null), else
        // their own and their team's (the management chain).
        private async Task<IReadOnlySet<Guid>?> SeenThroughAsync(User user, bool isAdmin) =>
            isAdmin ? null : (await assigneeResolver.LoadAsync(DateTime.UtcNow)).TeamOf(user.Id);

        // A running process is one of these people's when one of them started it, can act on it now, or acted on it.
        private static bool TakesPart(WorkflowInstance instance, IReadOnlySet<Guid> canAct, IReadOnlySet<Guid>? participants) =>
            participants is null || participants.Contains(instance.Initiatoruserid) || canAct.Overlaps(participants)
            || instance.WorkflowSteps.Any(s => s.WorkflowStepAction?.Actorid is Guid by && participants.Contains(by));

        // The list both pages show. participants: only the processes one of these people started, acted on, or can act on now.
        private async Task<ServiceResult<ProcessMonitorDto>> ListAsync(ProcessMonitorQuery query, IReadOnlySet<Guid>? participants)
        {
            var shown = ProcessMonitorDto.Views.FirstOrDefault(v => v == query.View) ?? ProcessMonitorDto.ViewAll;
            var limit = query.Take is int t && ProcessMonitorDto.Takes.Contains(t) ? t : ProcessMonitorDto.DefaultTake;
            var processId = query.ProcessId;
            var person = string.IsNullOrWhiteSpace(query.Person) ? null : query.Person.Trim();
            var now = DateTime.UtcNow;
            var assignees = await assigneeResolver.LoadAsync(now);

            // The person filter is a set of people: everyone whose name holds the words (as search matches them).
            HashSet<Guid>? people = null;
            if (person is not null)
            {
                var words = SearchText.Normalize(person);
                people = (await userRepository.GetAllAsync())
                    .Where(u => SearchText.Normalize($"{u.Firstname} {u.Lastname}").Contains(words))
                    .Select(u => u.Id).ToHashSet();
            }

            // Running: all of them (stuck and overdue are worked out on each), kept when they match the filters.
            var running = new List<MonitoredProcessDto>();
            foreach (var instance in await instanceRepository.GetRunningAsync())
            {
                if (processId is Guid id && instance.Templateworkflowid != id)
                    continue;
                var (dto, canAct) = await ToDtoAsync(instance, assignees, now);
                if (TakesPart(instance, canAct, participants) && (people is null || people.Contains(instance.Initiatoruserid) || canAct.Overlaps(people)))
                    running.Add(dto);
            }
            running = running.OrderByDescending(r => r.StartedAt).ToList();
            var completed = instanceRepository.CountFinished(InstanceStatus.Completed, processId, people, participants?.ToList());
            var cancelled = instanceRepository.CountFinished(InstanceStatus.Cancelled, processId, people, participants?.ToList());

            List<MonitoredProcessDto> list;
            int total;
            switch (shown)
            {
                case ProcessMonitorDto.ViewRunning:
                    (list, total) = (running, running.Count);
                    break;
                case ProcessMonitorDto.ViewStuck:
                    list = running.Where(r => r.IsStuck).ToList();
                    total = list.Count;
                    break;
                default:
                    InstanceStatus[] statuses = shown switch
                    {
                        ProcessMonitorDto.ViewCompleted => [InstanceStatus.Completed],
                        ProcessMonitorDto.ViewCancelled => [InstanceStatus.Cancelled],
                        _ => Finished
                    };
                    list = new List<MonitoredProcessDto>();
                    foreach (var instance in await instanceRepository.GetLatestAsync(statuses, processId, people, participants?.ToList(), limit))
                        list.Add((await ToDtoAsync(instance, assignees, now)).Dto);
                    if (shown == ProcessMonitorDto.ViewAll)
                        list = running.Concat(list).OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.RequestNumber).ToList();
                    total = shown switch
                    {
                        ProcessMonitorDto.ViewCompleted => completed,
                        ProcessMonitorDto.ViewCancelled => cancelled,
                        _ => running.Count + completed + cancelled
                    };
                    break;
            }

            return ServiceResult<ProcessMonitorDto>.Success(new ProcessMonitorDto
            {
                View = shown,
                Take = limit,
                ProcessId = processId,
                Person = person,
                ProcessOptions = (await templateRepository.GetAllAsync()).Where(p => !p.Isdeleted).OrderBy(p => p.Name)
                    .Select(p => new MonitorProcessOptionDto { Id = p.Id, Name = p.Name }).ToList(),
                Total = total,
                AllCount = running.Count + completed + cancelled,
                RunningCount = running.Count,
                StuckCount = running.Count(r => r.IsStuck),
                CompletedCount = completed,
                CancelledCount = cancelled,
                Processes = list.Take(limit).ToList()
            });
        }

        public async Task<ServiceResult<ProcessMonitorDto>> CancelAsync(Guid instanceId, ProcessMonitorQuery query)
        {
            if (currentUser.UserId is not Guid userId)
                return ServiceResult<ProcessMonitorDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            // The administrator who cancels is who process code sees acting ([Cancelled], SDK 1.17).
            var result = await engine.CancelAsync(instanceId, userId);
            return result.Succeeded
                ? await GetAsync(query)
                : ServiceResult<ProcessMonitorDto>.Fail(result.Error!, result.ErrorStatus);
        }

        // A process as the list shows it; a running one with the steps it waits on and who can act (CanAct: their
        // ids, for the person filter).
        private async Task<(MonitoredProcessDto Dto, HashSet<Guid> CanAct)> ToDtoAsync(WorkflowInstance instance, Assignees assignees, DateTime now)
        {
            var run = await versions.OfInstanceAsync(instance.Templateworkflowid, instance.Templateworkflowversionid);
            var waiting = new List<MonitoredStepDto>();
            var canAct = new HashSet<Guid>();
            if (instance.Status == InstanceStatus.Running)
            {
                var steps = run?.Template.TemplateWorkflowSteps.ToDictionary(s => s.Id) ?? new Dictionary<Guid, TemplateWorkflowStep>();
                foreach (var row in instance.WorkflowSteps.OrderBy(r => r.Createdat))
                {
                    if (!steps.TryGetValue(row.Templateworkflowstepid, out var step) || !WorkflowStepTypes.IsOpenTask(row, step.Steptype))
                        continue;
                    var resolution = assignees.Resolve(step, instance.Initiatoruserid, row.Id);
                    canAct.UnionWith(resolution.People.Select(p => p.User.Id));
                    waiting.Add(new MonitoredStepDto
                    {
                        StepId = row.Id,
                        StepName = step.Name,
                        Since = row.Createdat,
                        TimerAt = StepTimer.FiresAt(row, step, StepTimer.NeedsCalendar(step) ? await workingTimes.CompanyAsync() : null),
                        TimerAction = StepTimer.ActionName(step),
                        TimerProblem = row.Timerproblem,
                        People = resolution.People.Select(p => p.Label).ToList(),
                        Problem = resolution.NobodyReason
                    });
                }
            }
            return (new MonitoredProcessDto
            {
                InstanceId = instance.Id,
                RequestNumber = instance.Requestnumber,
                ProcessName = instance.TemplateWorkflow?.Name ?? string.Empty,
                Version = run?.Label,
                Status = instance.Status.ToString(),
                StartedBy = instance.User is null ? string.Empty : FullName(instance.User),
                StartedAt = instance.Startedat,
                CompletedAt = instance.Completedat,
                // Stuck: nobody can act on a step, or its timer tried and could not.
                IsStuck = waiting.Any(w => w.Problem is not null || w.TimerProblem is not null),
                Waiting = waiting
            }, canAct);
        }

        private static string FullName(User user) => $"{user.Firstname} {user.Lastname}";

    }
}
