using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Processes;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A sprint to choose (for a ticket, or for what a completed sprint leaves open).</summary>
    public record SprintOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Future, Active or Closed (a closed one is listed only for the ticket that is in it; it cannot be chosen).</summary>
        public string State { get; set; } = string.Empty;
    }

    /// <summary>A ticket as a row of the backlog (standard tickets only: a sub-task follows its parent, an epic shows as its tickets' chip).</summary>
    public record BacklogTicketDto
    {
        public Guid Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        /// <summary>ToDo, InProgress or Done.</summary>
        public string Category { get; set; } = string.Empty;
        public string? Priority { get; set; }
        /// <summary>The priority's colour level, 1 (the most important) ... 5 (PriorityLevels); null: no priority.</summary>
        public int? PriorityLevel { get; set; }
        /// <summary>Flagged: something holds it up.</summary>
        public bool IsFlagged { get; set; }
        public Guid? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public decimal? StoryPoints { get; set; }
        /// <summary>The epic it is under.</summary>
        public Guid? ParentId { get; set; }
        public string? ParentKey { get; set; }
        public string? ParentTitle { get; set; }
    }

    /// <summary>A sprint that is not closed, with its tickets in order and what they add up to.</summary>
    public record BacklogSprintDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Goal { get; set; }
        /// <summary>Future (not started) or Active (running).</summary>
        public string State { get; set; } = string.Empty;
        public DateTime? StartedAt { get; set; }
        /// <summary>The day it is planned to end (yyyy-MM-dd).</summary>
        public string? EndDate { get; set; }
        /// <summary>A running sprint whose end day has passed.</summary>
        public bool IsOverdue { get; set; }
        /// <summary>Its tickets by their status's category.</summary>
        public int ToDoCount { get; set; }
        public int InProgressCount { get; set; }
        public int DoneCount { get; set; }
        /// <summary>The story points of all its tickets, and of the finished ones.</summary>
        public decimal Points { get; set; }
        public decimal DonePoints { get; set; }
        /// <summary>Why it cannot be started now (another one runs, it is empty); null: it can, or it is running.</summary>
        public string? StartProblem { get; set; }
        public List<BacklogTicketDto> Tickets { get; set; } = new();
    }

    /// <summary>The Backlog screen of a project: its open sprints (the running one first), then the tickets planned nowhere.</summary>
    public record BacklogDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        /// <summary>The caller ("Only my tickets").</summary>
        public Guid UserId { get; set; }
        public List<BacklogSprintDto> Sprints { get; set; } = new();
        /// <summary>Unfinished tickets in no open sprint, in order.</summary>
        public List<BacklogTicketDto> Backlog { get; set; } = new();
        /// <summary>The filters: who has a ticket here, the types and the epics that occur.</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        public List<string> Types { get; set; } = new();
        public List<TicketRefDto> Epics { get; set; } = new();
    }

    /// <summary>A ticket dragged in the backlog: into a sprint (null: the backlog) and between two tickets (either may be missing).</summary>
    public record MoveBacklogTicketRequest(Guid TicketId, Guid? SprintId, Guid? AboveId, Guid? BelowId);

    /// <summary>A sprint's name, goal and planned end day (yyyy-MM-dd; empty: none yet). Starting it takes the same three.</summary>
    public record SaveSprintRequest(string? Name, string? Goal, string? EndDate);

    /// <summary>What the "Complete sprint" window shows: what the sprint ends with and where its open tickets may go.</summary>
    public record SprintCompleteFormDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int DoneCount { get; set; }
        public int OpenCount { get; set; }
        /// <summary>The sprints not started yet: the open tickets go to one of them, to a new sprint, or to the backlog.</summary>
        public List<SprintOptionDto> Sprints { get; set; } = new();
    }

    /// <summary>Where a completed sprint's unfinished tickets go: a new sprint, the sprint named, or (neither) the backlog.</summary>
    public record CompleteSprintRequest(Guid? MoveToSprintId, bool NewSprint);

    /// <summary>
    /// The Backlog screen (work tracking): planning a project's standard tickets - their order, and which sprint each
    /// is in. Tickets are moved by whoever may work in the project (through TicketBook, which records it); sprints are
    /// made, started, completed and removed by whoever administers it. A sprint's rules are SprintRules'. Completing a
    /// sprint moves its unfinished tickets on and closes it in one transaction; its finished tickets stay in it. Each
    /// write answers with the backlog as it is afterwards.
    /// </summary>
    public interface IBacklogService
    {
        Task<ServiceResult<BacklogDto>> GetAsync(string? code);
        Task<ServiceResult<BacklogDto>> MoveAsync(string? code, MoveBacklogTicketRequest request);
        Task<ServiceResult<BacklogDto>> CreateSprintAsync(string? code);
        Task<ServiceResult<BacklogDto>> SaveSprintAsync(Guid sprintId, SaveSprintRequest request);
        Task<ServiceResult<BacklogDto>> StartSprintAsync(Guid sprintId, SaveSprintRequest request);
        Task<ServiceResult<SprintCompleteFormDto>> GetCompleteFormAsync(Guid sprintId);
        Task<ServiceResult<BacklogDto>> CompleteSprintAsync(Guid sprintId, CompleteSprintRequest request);
        Task<ServiceResult<BacklogDto>> DeleteSprintAsync(Guid sprintId);
    }

    public sealed class BacklogService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        ITicketBook ticketBook,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        IProcessDataStore dataStore,
        ITicketNews news,
        IUnitOfWork unitOfWork) : IBacklogService
    {
        private static string OnlyRunning => Text.Of("projects.onlyRunningCompleted");

        private static ServiceResult<BacklogDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<BacklogDto>.Fail(message, status);

        private static ServiceResult<BacklogDto> Fail(TicketProblem problem) => Fail(problem.Message, problem.Status);

        public async Task<ServiceResult<BacklogDto>> GetAsync(string? code)
        {
            var (user, project, rights, problem) = await OpenAsync(projectAccess.Find(code));
            return problem is not null ? Fail(problem) : ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project!, rights));
        }

        public async Task<ServiceResult<BacklogDto>> MoveAsync(string? code, MoveBacklogTicketRequest request)
        {
            var (user, project, rights, problem) = await OpenAsync(projectAccess.Find(code));
            if (problem is not null)
                return Fail(problem);
            if (!rights.May(TicketPermissions.Schedule))
                return Fail(Text.Of("projects.cannotPlan"), HttpStatusCode.Forbidden);
            if (await ticketBook.PlanAsync(project!, request.TicketId, request.SprintId, request.AboveId, request.BelowId, user!) is { } notDone)
                return Fail(notDone);
            return ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project!, rights));
        }

        // ---- Sprints -------------------------------------------------------------------------

        public async Task<ServiceResult<BacklogDto>> CreateSprintAsync(string? code)
        {
            var (user, project, rights, problem) = await OpenAsync(projectAccess.Find(code), admin: true, App.Domain.Enums.ProjectFeatureKind.Sprints);
            if (problem is not null)
                return Fail(problem);
            await sprintRepository.AddAsync(NewSprint(project!.Id));
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(project.Id);
            return ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project, rights));
        }

        public async Task<ServiceResult<BacklogDto>> SaveSprintAsync(Guid sprintId, SaveSprintRequest request)
        {
            var (sprint, user, project, rights, problem) = await OpenSprintAsync(sprintId);
            if (problem is not null)
                return Fail(problem);
            if (SprintRules.StateOf(sprint!) == SprintState.Closed)
                return Fail(Text.Of("projects.closedSprintStays"));
            if (Described(request, out var name, out var goal, out var endDay) is string wrong)
                return Fail(wrong);
            // A running sprint keeps an end day, after the day it started.
            if (sprint!.Startedat is DateTime started && SprintRules.EndProblem(endDay, started) is string badEnd)
                return Fail(badEnd);
            (sprint.Name, sprint.Goal, sprint.Enddate) = (name, goal, endDay);
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(project!.Id);
            return ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project!, rights));
        }

        public async Task<ServiceResult<BacklogDto>> StartSprintAsync(Guid sprintId, SaveSprintRequest request)
        {
            var (sprint, user, project, rights, problem) = await OpenSprintAsync(sprintId);
            if (problem is not null)
                return Fail(problem);
            var projectId = project!.Id;
            var anotherRuns = await sprintRepository.AnyAsync(s => s.Projectid == projectId && s.Id != sprintId && s.Startedat != null && s.Completedat == null);
            var tickets = ticketRepository.Where(t => t.Projectsprintid == sprintId && !t.Isdeleted).Count();
            if (SprintRules.StartProblem(sprint!, anotherRuns, tickets) is string cannot)
                return Fail(cannot);
            var now = DateTime.UtcNow;
            if (Described(request, out var name, out var goal, out var endDay) is string wrong)
                return Fail(wrong);
            if (SprintRules.EndProblem(endDay, now) is string badEnd)
                return Fail(badEnd);
            (sprint!.Name, sprint.Goal, sprint.Enddate, sprint.Startedat) = (name, goal, endDay, now);
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(projectId);
            return ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project, rights));
        }

        public async Task<ServiceResult<SprintCompleteFormDto>> GetCompleteFormAsync(Guid sprintId)
        {
            var (sprint, _, project, _, problem) = await OpenSprintAsync(sprintId);
            if (problem is not null)
                return ServiceResult<SprintCompleteFormDto>.Fail(problem.Message, problem.Status);
            if (SprintRules.StateOf(sprint!) != SprintState.Active)
                return ServiceResult<SprintCompleteFormDto>.Fail(OnlyRunning);
            var projectId = project!.Id;
            var categories = ticketRepository.Where(t => t.Projectsprintid == sprintId && !t.Isdeleted)
                .Select(t => t.TicketStatus!.Category).ToList();
            var done = categories.Count(c => c == TicketStatusCategory.Done);
            return ServiceResult<SprintCompleteFormDto>.Success(new SprintCompleteFormDto
            {
                Id = sprint!.Id,
                Name = sprint.Name,
                DoneCount = done,
                OpenCount = categories.Count - done,
                Sprints = SprintRules.InOrder(sprintRepository.Where(s => s.Projectid == projectId && s.Startedat == null).ToList())
                    .Select(s => new SprintOptionDto { Id = s.Id, Name = s.Name, State = SprintRules.StateOf(s).ToString() })
                    .ToList()
            });
        }

        public async Task<ServiceResult<BacklogDto>> CompleteSprintAsync(Guid sprintId, CompleteSprintRequest request)
        {
            var (sprint, user, project, rights, problem) = await OpenSprintAsync(sprintId);
            if (problem is not null)
                return Fail(problem);
            if (SprintRules.StateOf(sprint!) != SprintState.Active)
                return Fail(OnlyRunning);

            await using var transaction = await dataStore.BeginAsync();
            // Where the unfinished tickets go: a new sprint, a sprint not started yet, or (neither) the backlog.
            var target = request.MoveToSprintId;
            if (request.NewSprint)
            {
                var next = NewSprint(project!.Id);
                await sprintRepository.AddAsync(next);
                await unitOfWork.SaveChangesAsync(); // it is there before a ticket points at it
                target = next.Id;
            }
            // The unfinished tickets leave at the sprint's own moment: its reports count them at its end (SprintHistory).
            var now = DateTime.UtcNow;
            if (await ticketBook.LeaveSprintAsync(project!, sprintId, target, everyTicket: false, user!, now) is { } notMoved)
                return Fail(notMoved); // nothing is kept: the transaction ends without a commit
            sprint!.Completedat = now;
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project!.Id);
            return ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project!, rights));
        }

        public async Task<ServiceResult<BacklogDto>> DeleteSprintAsync(Guid sprintId)
        {
            var (sprint, user, project, rights, problem) = await OpenSprintAsync(sprintId);
            if (problem is not null)
                return Fail(problem);
            if (SprintRules.StateOf(sprint!) != SprintState.Future)
                return Fail(Text.Of("projects.onlyFutureSprintRemoved"));

            await using var transaction = await dataStore.BeginAsync();
            // Its tickets go back to the backlog first (each as a change of the ticket), then the sprint goes.
            if (await ticketBook.LeaveSprintAsync(project!, sprintId, null, everyTicket: true, user!, DateTime.UtcNow) is { } notMoved)
                return Fail(notMoved);
            sprintRepository.Delete(sprint!);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project!.Id);
            return ServiceResult<BacklogDto>.Success(await BuildAsync(user!, project!, rights));
        }

        // A sprint as it is made: named by count, not started, no end day yet.
        private ProjectSprint NewSprint(Guid projectId) => new()
        {
            Id = Guid.NewGuid(),
            Projectid = projectId,
            Name = SprintRules.NextName(sprintRepository.Where(s => s.Projectid == projectId).Select(s => s.Name).ToList()),
            Createdat = DateTime.UtcNow
        };

        // What a request says about a sprint, checked: its name, its goal and its end day (null: none). The caller
        // decides whether the day may be missing.
        private static string? Described(SaveSprintRequest request, out string name, out string? goal, out DateTime? endDay)
        {
            name = request.Name?.Trim() ?? string.Empty;
            goal = string.IsNullOrWhiteSpace(request.Goal) ? null : request.Goal.Trim();
            endDay = null;
            return SprintRules.NameProblem(name)
                ?? SprintRules.GoalProblem(goal)
                ?? (SprintRules.TryDay(request.EndDate, out endDay) ? null : Text.Of("projects.endAsDay"));
        }

        // ---- Who is asking, about what -------------------------------------------------------

        // The caller and what they may do in the project; a problem when they may not see it (admin: not administer it).
        private async Task<(User? User, Project? Project, ProjectRights Rights, TicketProblem? Problem)> OpenAsync(Project? project, bool admin = false,
            App.Domain.Enums.ProjectFeatureKind needs = App.Domain.Enums.ProjectFeatureKind.Backlog)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, null, ProjectRights.None, new TicketProblem(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            if (project is null || project.Isdeleted)
                return (user, null, ProjectRights.None, new TicketProblem(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            TicketProblem? problem =
                !rights.CanBrowse ? new(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden)
                : admin && !rights.May(TicketPermissions.Sprints) ? new(Text.Of("tickets.missingPermission", new { permission = TicketPermissions.Of(TicketPermissions.Sprints)!.Label }), HttpStatusCode.Forbidden)
                : !projectAccess.FeaturesOf(project.Id).Contains(needs) ? new(ProjectFeatureRules.Off(needs))
                : null;
            return (user, project, rights, problem);
        }

        // A sprint (tracked, to change it) for someone who administers its project.
        private async Task<(ProjectSprint? Sprint, User? User, Project? Project, ProjectRights Rights, TicketProblem? Problem)> OpenSprintAsync(Guid sprintId)
        {
            var sprint = await sprintRepository.GetByIdAsync(sprintId);
            var project = sprint is null ? null : await projectRepository.GetByIdAsync(sprint.Projectid);
            var (user, _, rights, problem) = await OpenAsync(project, admin: true, App.Domain.Enums.ProjectFeatureKind.Sprints);
            if (sprint is null && user is not null)
                problem = new(Text.Of("projects.sprintNotFound"), HttpStatusCode.NotFound);
            return (sprint, user, project, rights, problem);
        }

        // ---- The screen ----------------------------------------------------------------------

        private async Task<BacklogDto> BuildAsync(User user, Project project, ProjectRights rights)
        {
            var projectId = project.Id;
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            var levels = PriorityLevels.Of(await priorityRepository.GetAllAsync());
            // Without Sprints no sprint is shown and every unfinished ticket is in the backlog; nothing is rewritten, so the
            // sprints come back as they were when Sprints is on again.
            var sprinting = projectAccess.FeaturesOf(projectId).Contains(ProjectFeatureKind.Sprints);
            var sprints = sprinting ? SprintRules.InOrder(sprintRepository.Where(s => s.Projectid == projectId && s.Completedat == null).ToList()).ToList() : [];
            var open = sprints.Select(s => s.Id).ToHashSet();
            var anotherRuns = sprints.Any(s => SprintRules.StateOf(s) == SprintState.Active);
            var today = DateTime.UtcNow.Date;

            // Standard tickets: the ones in an open sprint, and the unfinished ones in none (or left in a closed sprint and reopened).
            var rows = ticketRepository
                .Where(t => t.Projectid == projectId && !t.Isdeleted && t.TicketType!.Kind == TicketTypeKind.Standard
                    && ((sprinting && t.Projectsprintid != null && t.Sprint!.Completedat == null) || t.TicketStatus!.Category != TicketStatusCategory.Done))
                .Select(t => new
                {
                    t.Id,
                    t.Number,
                    t.Title,
                    TypeName = t.TicketType!.Name,
                    t.Ticketstatusid,
                    Priority = t.TicketPriority!.Name,
                    t.Ticketpriorityid,
                    t.Owneruserid,
                    OwnerFirst = t.Owner!.Firstname,
                    OwnerLast = t.Owner.Lastname,
                    t.Storypoints,
                    t.Parentticketid,
                    ParentNumber = (int?)t.Parent!.Number,
                    ParentTitle = t.Parent.Title,
                    t.Projectsprintid,
                    t.Backlogrank,
                    t.Isflagged
                })
                .ToList();
            var ordered = BacklogRanks.InOrder(rows, r => r.Backlogrank, r => r.Number)
                .Select(r =>
                {
                    var status = statuses.GetValueOrDefault(r.Ticketstatusid);
                    var category = status?.Category ?? TicketStatusCategory.ToDo;
                    return (Sprint: r.Projectsprintid is Guid sprint && open.Contains(sprint) ? sprint : (Guid?)null,
                        Category: category,
                        Row: new BacklogTicketDto
                        {
                            Id = r.Id,
                            Key = TicketKeys.Of(project.Code, r.Number),
                            Title = r.Title,
                            Type = r.TypeName,
                            Status = status?.Name ?? string.Empty,
                            Category = category.ToString(),
                            Priority = r.Priority,
                            PriorityLevel = levels.LevelOf(r.Ticketpriorityid),
                            IsFlagged = r.Isflagged,
                            OwnerId = r.Owneruserid,
                            OwnerName = r.Owneruserid is null ? null : PersonName.Of(r.OwnerFirst, r.OwnerLast),
                            StoryPoints = r.Storypoints,
                            ParentId = r.Parentticketid,
                            ParentKey = r.ParentNumber is int parent ? TicketKeys.Of(project.Code, parent) : null,
                            ParentTitle = r.ParentTitle
                        });
                })
                .ToList();

            return new BacklogDto
            {
                Project = projectAccess.HeaderOf(project, rights),
                UserId = user.Id,
                Sprints = sprints.Select(s =>
                {
                    var mine = ordered.Where(x => x.Sprint == s.Id).ToList();
                    var state = SprintRules.StateOf(s);
                    return new BacklogSprintDto
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Goal = s.Goal,
                        State = state.ToString(),
                        StartedAt = s.Startedat,
                        EndDate = s.Enddate?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture),
                        IsOverdue = state == SprintState.Active && s.Enddate is DateTime end && end.Date < today,
                        ToDoCount = mine.Count(x => x.Category == TicketStatusCategory.ToDo),
                        InProgressCount = mine.Count(x => x.Category == TicketStatusCategory.InProgress),
                        DoneCount = mine.Count(x => x.Category == TicketStatusCategory.Done),
                        Points = mine.Sum(x => x.Row.StoryPoints ?? 0),
                        DonePoints = mine.Where(x => x.Category == TicketStatusCategory.Done).Sum(x => x.Row.StoryPoints ?? 0),
                        StartProblem = state == SprintState.Future ? SprintRules.StartProblem(s, anotherRuns, mine.Count) : null,
                        Tickets = mine.Select(x => x.Row).ToList()
                    };
                }).ToList(),
                Backlog = ordered.Where(x => x.Sprint is null && x.Category != TicketStatusCategory.Done).Select(x => x.Row).ToList(),
                People = ordered.Where(x => x.Row.OwnerId is not null)
                    .GroupBy(x => x.Row.OwnerId!.Value)
                    .Select(g => new PersonOptionDto { Id = g.Key, Name = g.First().Row.OwnerName ?? string.Empty })
                    .OrderBy(p => p.Name)
                    .ToList(),
                Types = ordered.Select(x => x.Row.Type).Distinct().OrderBy(t => t).ToList(),
                Epics = ordered.Where(x => x.Row.ParentId is not null)
                    .GroupBy(x => x.Row.ParentId!.Value)
                    .Select(g => new TicketRefDto { Id = g.Key, Key = g.First().Row.ParentKey ?? string.Empty, Title = g.First().Row.ParentTitle ?? string.Empty })
                    .OrderBy(e => e.Key)
                    .ToList()
            };
        }
    }
}
