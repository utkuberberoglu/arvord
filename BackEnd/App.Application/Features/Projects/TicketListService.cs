using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A ticket as a row of the Tickets list.</summary>
    public record TicketRowDto
    {
        public Guid Id { get; set; }
        /// <summary>ERP-12.</summary>
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        /// <summary>Epic, Standard or SubTask.</summary>
        public string Kind { get; set; } = string.Empty;
        public Guid StatusId { get; set; }
        public string Status { get; set; } = string.Empty;
        /// <summary>ToDo, InProgress or Done.</summary>
        public string Category { get; set; } = string.Empty;
        public string? Priority { get; set; }
        /// <summary>The priority's colour level, 1 (the most important) ... 5 (PriorityLevels); null: no priority.</summary>
        public int? PriorityLevel { get; set; }
        public Guid? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public Guid ReporterId { get; set; }
        public string ReporterName { get; set; } = string.Empty;
        /// <summary>Its sprint (a sub-task's is its parent's); null: none.</summary>
        public string? Sprint { get; set; }
        public decimal? StoryPoints { get; set; }
        /// <summary>yyyy-MM-dd.</summary>
        public string? DueDate { get; set; }
        /// <summary>Its last change (its creation when it never changed).</summary>
        public DateTime UpdatedAt { get; set; }
        /// <summary>The key of the moves it may make (TicketListDto.Moves): tickets of the same type in the same status share them.</summary>
        public string MoveKey { get; set; } = string.Empty;
        public List<string> Labels { get; set; } = new();
    }

    /// <summary>A status to filter by, with its category (the list groups them).</summary>
    public record TicketStatusOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>The Tickets screen of a project: the page of rows asked for, how many match, and what can be filtered by.</summary>
    public record TicketListDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        /// <summary>The caller ("Only my tickets").</summary>
        public Guid UserId { get; set; }
        public List<TicketRowDto> Rows { get; set; } = new();
        /// <summary>How many tickets match the filters (Rows is the first Take of them).</summary>
        public int Total { get; set; }
        public int Take { get; set; }
        /// <summary>The counts one may choose to show.</summary>
        public List<int> Takes { get; set; } = new();
        /// <summary>The moves by TicketRowDto.MoveKey; empty for someone who cannot work in the project.</summary>
        public Dictionary<string, List<TicketMoveDto>> Moves { get; set; } = new();
        /// <summary>Who a ticket can be given to (the project's workers); empty for someone who cannot work in it.</summary>
        public List<PersonOptionDto> Workers { get; set; } = new();
        /// <summary>The people who have tickets in the project (the person filter).</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        public List<TicketTypeOptionDto> Types { get; set; } = new();
        public List<TicketStatusOptionDto> Statuses { get; set; } = new();
        public List<TicketOptionDto> Priorities { get; set; } = new();
        public List<TicketOptionDto> Sprints { get; set; } = new();
        /// <summary>The project's labels (the label filter).</summary>
        public List<TicketOptionDto> Labels { get; set; } = new();
        /// <summary>The project's components (the component filter, 2026-12-10).</summary>
        public List<TicketOptionDto> Components { get; set; } = new();
        /// <summary>The saved filters the caller sees (their own, the shared ones, the board's).</summary>
        public List<TicketFilterDto> Filters { get; set; } = new();
        /// <summary>The project's versions that are not archived (for someone who may edit tickets).</summary>
        public List<TicketOptionDto> Versions { get; set; } = new();
    }

    /// <summary>
    /// What the Tickets list shows (the page's address carries it): text (a key opens straight to that ticket; other
    /// text is looked for in titles), type, status, owner (a person's Id, or "none"), priority (an Id or "none"),
    /// sprint (an Id or "backlog"), hiding finished tickets, the sort column and direction, how many rows, a label.
    /// </summary>
    public record TicketListQuery(string? Q, Guid? Type, Guid? Status, string? Owner, string? Priority, string? Sprint,
        bool? HideDone, string? Sort, bool? Desc, int? Take, Guid? Label = null, string? Component = null);

    /// <summary>
    /// The Tickets screen (user decision 2026-10-30, Jira's list): a project's tickets as a table, filtered, sorted and
    /// cut in the database - only the rows shown are read. Moving a ticket and giving it to someone are the ticket's own
    /// endpoints (TicketBook); this screen only reads.
    /// </summary>
    public interface ITicketListService
    {
        Task<ServiceResult<TicketListDto>> GetAsync(string? code, TicketListQuery query);
    }

    public sealed class TicketListService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IUserRepository userRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<ProjectLabel> labelRepository,
        IGenericRepository<ProjectTicketLabel> ticketLabelRepository,
        IGenericRepository<ProjectVersion> versionRepository,
        IProjectFiltersService filters,
        ITicketMoveRights moveRights,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        IGenericRepository<ProjectComponent> componentRepository) : ITicketListService
    {
        private static readonly int[] TakeOptions = [100, 500, 1000];

        public async Task<ServiceResult<TicketListDto>> GetAsync(string? code, TicketListQuery query)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<TicketListDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var project = projectAccess.Find(code);
            if (project is null)
                return ServiceResult<TicketListDto>.Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound);
            var grants = await permissionResolver.LoadAsync();
            var rights = projectAccess.RightsOf(grants, user, project);
            if (!rights.CanBrowse)
                return ServiceResult<TicketListDto>.Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden);

            var projectId = project.Id;
            var take = query.Take is int t && TakeOptions.Contains(t) ? t : TakeOptions[0];
            var filtered = TicketFilter.Apply(ticketRepository.Where(x => x.Projectid == projectId && !x.Isdeleted),
                ticketLabelRepository.Where(l => true), ticketComponentRepository.Where(c => true), project, query, user.Id);
            var total = filtered.Count();
            var rows = Sort(filtered, query.Sort, query.Desc == true)
                .Take(take)
                .Select(x => new
                {
                    x.Id,
                    x.Number,
                    x.Title,
                    x.Tickettypeid,
                    TypeName = x.TicketType!.Name,
                    x.TicketType.Kind,
                    x.Ticketstatusid,
                    x.Ticketpriorityid,
                    Priority = x.TicketPriority!.Name,
                    x.Owneruserid,
                    OwnerFirst = x.Owner!.Firstname,
                    OwnerLast = x.Owner.Lastname,
                    x.Reporteruserid,
                    ReporterFirst = x.Reporter!.Firstname,
                    ReporterLast = x.Reporter.Lastname,
                    Sprint = x.Sprint!.Name ?? x.Parent!.Sprint!.Name,
                    x.Storypoints,
                    x.Duedate,
                    Updated = x.Updatedat ?? x.Createdat
                })
                .ToList();

            var rowIds = rows.Select(r => r.Id).ToList();
            var labelsOf = ticketLabelRepository.Where(l => rowIds.Contains(l.Projectticketid))
                .Select(l => new { l.Projectticketid, l.Label!.Name }).ToList()
                .ToLookup(l => l.Projectticketid, l => l.Name);
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            var levels = PriorityLevels.Of(await priorityRepository.GetAllAsync());
            static string MoveKey(Guid typeId, Guid statusId) => $"{typeId:N}:{statusId:N}";
            var flowOf = projectTypeRepository.Where(x => x.Ticketsetupid == setups.SetupIdOf(projectId))
                .Select(x => new { x.Tickettypeid, x.Ticketworkflowid }).ToList()
                .ToDictionary(x => x.Tickettypeid, x => x.Ticketworkflowid);
            var flowIds = flowOf.Values.Distinct().ToList();
            var transitions = transitionRepository.Where(x => flowIds.Contains(x.Ticketworkflowid)).ToList().ToLookup(x => x.Ticketworkflowid);

            var moves = new Dictionary<string, List<TicketMoveDto>>();
            var mayTake = rights.May(TicketPermissions.Transition) ? await moveRights.ForAsync(user, transitions.SelectMany(g => g).ToList(), grants) : null;
            if (mayTake is not null)
                foreach (var (typeId, statusId) in rows.Select(r => (r.Tickettypeid, r.Ticketstatusid)).Distinct())
                    if (flowOf.TryGetValue(typeId, out var flow))
                        moves[MoveKey(typeId, statusId)] = TicketFlow.MovesFrom(transitions[flow], statusId, mayTake)
                            .Select(m => new TicketMoveDto
                            {
                                TransitionId = m.TransitionId,
                                Name = m.Name,
                                ToStatus = statuses.TryGetValue(m.ToStatusId, out var to) ? to.Name : string.Empty,
                                ToCategory = to?.Category.ToString() ?? string.Empty
                            })
                            .ToList();

            // The statuses the project's workflows have, to do → done (the filter).
            var flowStatuses = new HashSet<Guid>();
            foreach (var flow in workflowRepository.Where(w => flowIds.Contains(w.Id)).ToList())
                flowStatuses.UnionWith(TicketFlow.StatusesOf(flow, transitions[flow.Id]));
            var owners = ticketRepository.Where(x => x.Projectid == projectId && !x.Isdeleted && x.Owneruserid != null)
                .Select(x => new { Id = x.Owneruserid!.Value, x.Owner!.Firstname, x.Owner.Lastname }).Distinct().ToList();
            var users = await userRepository.GetAllAsync();

            return ServiceResult<TicketListDto>.Success(new TicketListDto
            {
                Project = projectAccess.HeaderOf(project, rights),
                UserId = user.Id,
                Total = total,
                Take = take,
                Takes = TakeOptions.ToList(),
                Rows = rows.Select(r => new TicketRowDto
                {
                    Id = r.Id,
                    Key = TicketKeys.Of(project.Code, r.Number),
                    Title = r.Title,
                    Type = r.TypeName,
                    Kind = r.Kind.ToString(),
                    StatusId = r.Ticketstatusid,
                    Status = statuses.TryGetValue(r.Ticketstatusid, out var status) ? status.Name : string.Empty,
                    Category = status?.Category.ToString() ?? string.Empty,
                    Priority = r.Priority,
                    PriorityLevel = levels.LevelOf(r.Ticketpriorityid),
                    OwnerId = r.Owneruserid,
                    OwnerName = r.Owneruserid is null ? null : PersonName.Of(r.OwnerFirst, r.OwnerLast),
                    ReporterId = r.Reporteruserid,
                    ReporterName = PersonName.Of(r.ReporterFirst, r.ReporterLast),
                    Sprint = r.Sprint,
                    StoryPoints = r.Storypoints,
                    DueDate = r.Duedate?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture),
                    UpdatedAt = r.Updated,
                    MoveKey = MoveKey(r.Tickettypeid, r.Ticketstatusid),
                    Labels = labelsOf[r.Id].OrderBy(n => n).ToList()
                }).ToList(),
                Moves = moves,
                Workers = rights.May(TicketPermissions.Assign)
                    ? projectAccess.WorkersOf(grants, project, users).Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) }).ToList()
                    : [],
                People = owners.Select(o => new PersonOptionDto { Id = o.Id, Name = PersonName.Of(o.Firstname, o.Lastname) }).OrderBy(p => p.Name).ToList(),
                Types = projectTypeRepository.Where(x => x.Ticketsetupid == setups.SetupIdOf(projectId))
                    .Select(x => x.TicketType!).ToList()
                    .OrderBy(x => x.Sortorder).ThenBy(x => x.Name)
                    .Select(x => new TicketTypeOptionDto { Id = x.Id, Name = x.Name, Kind = x.Kind.ToString() }).ToList(),
                Statuses = flowStatuses.Where(statuses.ContainsKey).Select(id => statuses[id])
                    .OrderBy(s => CategoryPlace(s.Category)).ThenBy(s => s.Name)
                    .Select(s => new TicketStatusOptionDto { Id = s.Id, Name = s.Name, Category = s.Category.ToString() }).ToList(),
                Priorities = (await priorityRepository.GetAllAsync()).Where(p => !p.Isdeleted).OrderBy(p => p.Sortorder)
                    .Select(p => new TicketOptionDto { Id = p.Id, Name = p.Name }).ToList(),
                Sprints = SprintRules.InOrder(sprintRepository.Where(s => s.Projectid == projectId).ToList())
                    .Select(s => new TicketOptionDto
                    {
                        Id = s.Id,
                        Name = SprintRules.StateOf(s) switch { SprintState.Active => Text.Of("projects.sprintRunning", new { name = s.Name }), SprintState.Closed => Text.Of("projects.sprintClosed", new { name = s.Name }), _ => s.Name }
                    }).ToList(),
                Labels = labelRepository.Where(l => l.Projectid == projectId && !l.Isdeleted).OrderBy(l => l.Name)
                    .Select(l => new TicketOptionDto { Id = l.Id, Name = l.Name }).ToList(),
                Components = componentRepository.Where(c => c.Projectid == projectId && !c.Isdeleted).OrderBy(c => c.Name)
                    .Select(c => new TicketOptionDto { Id = c.Id, Name = c.Name }).ToList(),
                Filters = filters.ListOf(project, user, rights),
                Versions = rights.May(TicketPermissions.Edit)
                    ? versionRepository.Where(v => v.Projectid == projectId && !v.Isdeleted && !v.Isarchived).OrderBy(v => v.Sortorder).ThenBy(v => v.Name)
                        .Select(v => new TicketOptionDto { Id = v.Id, Name = v.Name }).ToList()
                    : []
            });
        }

        // The sort column (the key by default), then the key so that equal rows keep one order.
        private static IQueryable<ProjectTicket> Sort(IQueryable<ProjectTicket> tickets, string? column, bool descending)
        {
            IOrderedQueryable<ProjectTicket> By<TKey>(System.Linq.Expressions.Expression<Func<ProjectTicket, TKey>> key) =>
                descending ? tickets.OrderByDescending(key) : tickets.OrderBy(key);
            var sorted = column switch
            {
                "title" => By(x => x.Title),
                "type" => By(x => x.TicketType!.Sortorder),
                "status" => By(x => x.TicketStatus!.Category == TicketStatusCategory.ToDo ? 0 : x.TicketStatus.Category == TicketStatusCategory.InProgress ? 1 : 2),
                "owner" => By(x => x.Owner!.Firstname + " " + x.Owner.Lastname),
                "reporter" => By(x => x.Reporter!.Firstname + " " + x.Reporter.Lastname),
                "priority" => By(x => x.TicketPriority!.Sortorder),
                "sprint" => By(x => x.Sprint!.Name ?? x.Parent!.Sprint!.Name),
                "points" => By(x => x.Storypoints),
                "due" => By(x => x.Duedate),
                "updated" => By(x => x.Updatedat ?? x.Createdat),
                _ => By(x => x.Number)
            };
            return descending ? sorted.ThenByDescending(x => x.Number) : sorted.ThenBy(x => x.Number);
        }

        private static int CategoryPlace(TicketStatusCategory category) => category switch
        {
            TicketStatusCategory.ToDo => 0,
            TicketStatusCategory.InProgress => 1,
            _ => 2
        };
    }
}
