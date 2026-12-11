using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A status shown in a board column.</summary>
    public record BoardStatusDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>ToDo, InProgress or Done.</summary>
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>A ticket as a card on the board.</summary>
    public record BoardCardDto
    {
        public Guid Id { get; set; }
        /// <summary>ERP-12.</summary>
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        /// <summary>Standard or SubTask (epics are not cards).</summary>
        public string Kind { get; set; } = string.Empty;
        public Guid StatusId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Priority { get; set; }
        /// <summary>The priority's colour level, 1 (the most important) ... 5 (PriorityLevels); null: no priority.</summary>
        public int? PriorityLevel { get; set; }
        /// <summary>Flagged: something holds it up.</summary>
        public bool IsFlagged { get; set; }
        public Guid? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public decimal? StoryPoints { get; set; }
        /// <summary>The ticket above it (its epic, or a sub-task's ticket), shown as a chip.</summary>
        public string? ParentKey { get; set; }
        public string? ParentTitle { get; set; }
        /// <summary>Its component (the first by name when it has several), for the component swimlanes (2026-12-10); null: none.</summary>
        public string? Component { get; set; }
        /// <summary>Its epic (a sub-task: its parent's), for the epic swimlanes; null: none.</summary>
        public Guid? EpicId { get; set; }
        /// <summary>The key of the moves it may make (BoardDto.Moves); cards of the same type in the same status share them.</summary>
        public string MoveKey { get; set; } = string.Empty;
    }

    public record BoardColumnDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<BoardStatusDto> Statuses { get; set; } = new();
        /// <summary>In the order they are shown.</summary>
        public List<BoardCardDto> Cards { get; set; } = new();
        /// <summary>How many cards it should hold at most (null: no limit); over it is a warning, never refused (BoardLayout.OverLimit).</summary>
        public int? WipLimit { get; set; }
        public bool IsOverLimit { get; set; }
    }

    /// <summary>A quick filter of the board: its name and the cards it lets through (the browser keeps the cards every chosen one lets through).</summary>
    public record BoardQuickFilterDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<Guid> Cards { get; set; } = new();
    }

    /// <summary>A move a card may make: the transition, where it leads, and the column that status is in (null: not on the board).</summary>
    public record BoardMoveDto
    {
        public Guid TransitionId { get; set; }
        /// <summary>What the transition is called ("Start progress").</summary>
        public string Name { get; set; } = string.Empty;
        public Guid ToStatusId { get; set; }
        public string ToStatus { get; set; } = string.Empty;
        public Guid? ColumnId { get; set; }
    }

    /// <summary>The project's running sprint, as the strip over the board shows it.</summary>
    public record BoardSprintDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Goal { get; set; }
        /// <summary>The day it is planned to end (yyyy-MM-dd).</summary>
        public string? EndDate { get; set; }
        /// <summary>Its end day has passed.</summary>
        public bool IsOverdue { get; set; }
    }

    /// <summary>The Board screen of a project.</summary>
    public record BoardDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        /// <summary>The caller ("Only my tickets").</summary>
        public Guid UserId { get; set; }
        /// <summary>
        /// The running sprint: the board shows its tickets and their sub-tasks, finished ones too. Null: no sprint is
        /// running and the board shows all the project's tickets (finished ones for DoneDays).
        /// </summary>
        public BoardSprintDto? Sprint { get; set; }
        public List<BoardColumnDto> Columns { get; set; } = new();
        /// <summary>The moves by BoardCardDto.MoveKey; empty for someone who cannot work in the project.</summary>
        public Dictionary<string, List<BoardMoveDto>> Moves { get; set; } = new();
        /// <summary>The people who have a card on the board (the filter).</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>The ticket types on the board (the filter).</summary>
        public List<string> Types { get; set; } = new();
        /// <summary>Tickets in a status that has no column: they are not on the board.</summary>
        public int UnmappedCount { get; set; }
        public List<string> UnmappedStatuses { get; set; } = new();
        /// <summary>Finished tickets are shown for this many days after their last change.</summary>
        public int DoneDays { get; set; }
        /// <summary>The epics the cards are under, in backlog order (the epic swimlanes).</summary>
        public List<TicketRefDto> Epics { get; set; } = new();
        public List<BoardQuickFilterDto> QuickFilters { get; set; } = new();
    }

    /// <summary>Moves a card: takes a transition (null: stays in its status) and/or places it between two cards (either may be missing).</summary>
    public record MoveCardRequest(Guid TicketId, Guid? TransitionId, Guid? AboveId, Guid? BelowId);

    /// <summary>
    /// The Board screen: a project's columns with its tickets as cards, and moving a card. A card is in the column of
    /// its status; dragging it to another column takes a transition of its workflow - which columns a card may go to
    /// is decided here (TicketFlow), never in the browser. Epics are not cards (they show as a chip on their tickets).
    /// While a sprint runs the board is that sprint's: its tickets and their sub-tasks. Otherwise it is all the
    /// project's tickets, finished ones staying for a while (TicketOption.DoneDaysOnBoard), by their last change.
    /// </summary>
    public interface IBoardService
    {
        Task<ServiceResult<BoardDto>> GetAsync(string? code);
        Task<ServiceResult<BoardDto>> MoveAsync(string? code, MoveCardRequest request);
    }

    public sealed class BoardService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        ITicketBook ticketBook,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<ProjectBoardColumn> columnRepository,
        IGenericRepository<ProjectBoardColumnStatus> columnStatusRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        IGenericRepository<ProjectTicketLabel> ticketLabelRepository,
        IGenericRepository<ProjectFilter> filterRepository,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        IGenericRepository<ProjectComponent> componentRepository,
        ITicketMoveRights moveRights,
        IOptions<TicketOption> options) : IBoardService
    {
        public async Task<ServiceResult<BoardDto>> GetAsync(string? code)
        {
            var (user, project, rights, problem) = await OpenAsync(code);
            return problem ?? ServiceResult<BoardDto>.Success(await BuildAsync(user!, project!, rights));
        }

        public async Task<ServiceResult<BoardDto>> MoveAsync(string? code, MoveCardRequest request)
        {
            var (user, project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return problem;
            // A move to another status needs "Move tickets"; a new place in its column, "Plan" (ordering) or "Move tickets".
            if (request.TransitionId is not null ? !rights.May(TicketPermissions.Transition)
                : !(rights.May(TicketPermissions.Schedule) || rights.May(TicketPermissions.Transition)))
                return ServiceResult<BoardDto>.Fail(Text.Of("projects.cannotMove"), HttpStatusCode.Forbidden);
            if (await ticketBook.MoveAsync(project!, request.TicketId, request.TransitionId, request.AboveId, request.BelowId, user!) is { } moveProblem)
                return ServiceResult<BoardDto>.Fail(moveProblem.Message, moveProblem.Status);
            return ServiceResult<BoardDto>.Success(await BuildAsync(user!, project!, rights));
        }

        // The caller, the project and what they may do in it; a problem when they may not see it.
        private async Task<(User? User, Project? Project, ProjectRights Rights, ServiceResult<BoardDto>? Problem)> OpenAsync(string? code)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, null, ProjectRights.None, ServiceResult<BoardDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            var project = projectAccess.Find(code);
            if (project is null)
                return (user, null, ProjectRights.None, ServiceResult<BoardDto>.Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            return rights.CanBrowse
                ? (user, project, rights, null)
                : (user, project, rights, ServiceResult<BoardDto>.Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden));
        }

        private async Task<BoardDto> BuildAsync(User user, Project project, ProjectRights rights)
        {
            var projectId = project.Id;
            var columns = columnRepository.Where(c => c.Projectid == projectId).OrderBy(c => c.Sortorder).ThenBy(c => c.Name).ToList();
            var mapping = columnStatusRepository.Where(m => m.Projectid == projectId).ToList();
            var columnOf = BoardLayout.ColumnOf(mapping);
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            var levels = PriorityLevels.Of(await priorityRepository.GetAllAsync());

            var days = options.Value.DoneDaysOnBoard;
            var now = DateTime.UtcNow;
            var since = now.AddDays(-days);
            // The running sprint's tickets (and their sub-tasks), or - none running - every ticket not finished long ago.
            var sprint = projectAccess.FeaturesOf(projectId).Contains(App.Domain.Enums.ProjectFeatureKind.Sprints)
                ? sprintRepository.Where(s => s.Projectid == projectId && s.Startedat != null && s.Completedat == null).FirstOrDefault()
                : null; // Kanban: no sprint, the whole board
            var sprintId = sprint?.Id;
            var tickets = ticketRepository.Where(t => t.Projectid == projectId && !t.Isdeleted && t.TicketType!.Kind != TicketTypeKind.Epic);
            tickets = sprintId is null
                ? tickets.Where(t => t.TicketStatus!.Category != TicketStatusCategory.Done || (t.Updatedat ?? t.Createdat) >= since)
                : tickets.Where(t => t.Projectsprintid == sprintId || t.Parent!.Projectsprintid == sprintId);
            var rows = tickets
                .Select(t => new
                {
                    t.Id,
                    t.Number,
                    t.Title,
                    t.Tickettypeid,
                    TypeName = t.TicketType!.Name,
                    t.TicketType.Kind,
                    t.Ticketstatusid,
                    Priority = t.TicketPriority!.Name,
                    t.Ticketpriorityid,
                    t.Owneruserid,
                    OwnerFirst = t.Owner!.Firstname,
                    OwnerLast = t.Owner.Lastname,
                    t.Storypoints,
                    ParentNumber = (int?)t.Parent!.Number,
                    ParentTitle = t.Parent.Title,
                    t.Backlogrank,
                    t.Isflagged,
                    t.Parentticketid,
                    GrandParentId = t.Parent.Parentticketid
                })
                .ToList();
            var ordered = BacklogRanks.InOrder(rows, r => r.Backlogrank, r => r.Number).ToList();
            // Each card's component (its first by name), for the component swimlanes.
            var cardIds = rows.Select(r => r.Id).ToList();
            var componentOf = (from c in ticketComponentRepository.Where(c => cardIds.Contains(c.Projectticketid))
                               join p in componentRepository.Where(p => !p.Isdeleted) on c.Projectcomponentid equals p.Id
                               select new { c.Projectticketid, p.Name }).ToList()
                .GroupBy(x => x.Projectticketid).ToDictionary(g => g.Key, g => g.Min(x => x.Name));

            static string MoveKey(Guid typeId, Guid statusId) => $"{typeId:N}:{statusId:N}";
            var cards = ordered.Select(r => (r.Ticketstatusid, Card: new BoardCardDto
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
                IsFlagged = r.Isflagged,
                OwnerId = r.Owneruserid,
                OwnerName = r.Owneruserid is null ? null : PersonName.Of(r.OwnerFirst, r.OwnerLast),
                StoryPoints = r.Storypoints,
                ParentKey = r.ParentNumber is int parent ? TicketKeys.Of(project.Code, parent) : null,
                ParentTitle = r.ParentTitle,
                Component = componentOf.GetValueOrDefault(r.Id),
                EpicId = r.Kind == TicketTypeKind.SubTask ? r.GrandParentId : r.Parentticketid,
                MoveKey = MoveKey(r.Tickettypeid, r.Ticketstatusid)
            })).ToList();

            // The moves a card may make, once for each (type, status) on the board: the type's workflow in this project.
            var moves = new Dictionary<string, List<BoardMoveDto>>();
            if (rights.May(TicketPermissions.Transition))
            {
                var flowOf = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId))
                    .Select(t => new { t.Tickettypeid, t.Ticketworkflowid }).ToList()
                    .ToDictionary(t => t.Tickettypeid, t => t.Ticketworkflowid);
                var flowIds = flowOf.Values.Distinct().ToList();
                var transitions = transitionRepository.Where(t => flowIds.Contains(t.Ticketworkflowid)).ToList().ToLookup(t => t.Ticketworkflowid);
                var mayTake = await moveRights.ForAsync(user, transitions.SelectMany(g => g).ToList());
                foreach (var (typeId, statusId) in ordered.Select(r => (r.Tickettypeid, r.Ticketstatusid)).Distinct())
                    if (flowOf.TryGetValue(typeId, out var flow))
                        moves[MoveKey(typeId, statusId)] = TicketFlow.MovesFrom(transitions[flow], statusId, mayTake)
                            .Select(m => new BoardMoveDto
                            {
                                TransitionId = m.TransitionId,
                                Name = m.Name,
                                ToStatusId = m.ToStatusId,
                                ToStatus = statuses.TryGetValue(m.ToStatusId, out var to) ? to.Name : string.Empty,
                                ColumnId = columnOf.TryGetValue(m.ToStatusId, out var column) ? column : (Guid?)null
                            })
                            .ToList();
            }

            var unmapped = cards.Where(c => !columnOf.ContainsKey(c.Ticketstatusid)).ToList();
            var shown = cards.Where(c => columnOf.ContainsKey(c.Ticketstatusid)).ToList();

            // The epics the cards are under (the epic swimlanes), in backlog order.
            var epicIds = shown.Select(x => x.Card.EpicId).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
            var epics = epicIds.Count == 0 ? [] : BacklogRanks.InOrder(
                    ticketRepository.Where(t => epicIds.Contains(t.Id)).Select(t => new { t.Id, t.Number, t.Title, t.Backlogrank }).ToList(),
                    e => e.Backlogrank, e => e.Number)
                .Select(e => new TicketRefDto { Id = e.Id, Key = TicketKeys.Of(project.Code, e.Number), Title = e.Title }).ToList();
            // The board's quick filters: the cards each lets through (TicketFilter, as on the Tickets list).
            var shownIds = shown.Select(x => x.Card.Id).ToHashSet();
            var quickFilters = filterRepository.Where(f => f.Projectid == projectId && f.Userid == null).OrderBy(f => f.Name).ToList()
                .Select(f => new BoardQuickFilterDto
                {
                    Id = f.Id,
                    Name = f.Name,
                    Cards = TicketFilter.Apply(tickets, ticketLabelRepository.Where(l => true), ticketComponentRepository.Where(c => true), project, TicketFilter.Read(f.Query), user.Id)
                        .Select(t => t.Id).ToList().Where(shownIds.Contains).ToList()
                }).ToList();
            return new BoardDto
            {
                Project = projectAccess.HeaderOf(project, rights),
                UserId = user.Id,
                Sprint = sprint is null ? null : new BoardSprintDto
                {
                    Id = sprint.Id,
                    Name = sprint.Name,
                    Goal = sprint.Goal,
                    EndDate = sprint.Enddate?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture),
                    IsOverdue = sprint.Enddate is DateTime end && end.Date < now.Date
                },
                Columns = columns.Select(c => new BoardColumnDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Statuses = mapping.Where(m => m.Projectboardcolumnid == c.Id && statuses.ContainsKey(m.Ticketstatusid))
                        .Select(m => statuses[m.Ticketstatusid])
                        .OrderBy(s => s.Name)
                        .Select(s => new BoardStatusDto { Id = s.Id, Name = s.Name, Category = s.Category.ToString() })
                        .ToList(),
                    Cards = shown.Where(x => columnOf[x.Ticketstatusid] == c.Id).Select(x => x.Card).ToList(),
                    WipLimit = c.Wiplimit,
                    IsOverLimit = BoardLayout.OverLimit(shown.Count(x => columnOf[x.Ticketstatusid] == c.Id), c.Wiplimit)
                }).ToList(),
                Moves = moves,
                People = shown.Where(x => x.Card.OwnerId is not null)
                    .GroupBy(x => x.Card.OwnerId!.Value)
                    .Select(g => new PersonOptionDto { Id = g.Key, Name = g.First().Card.OwnerName ?? string.Empty })
                    .OrderBy(p => p.Name)
                    .ToList(),
                Types = shown.Select(x => x.Card.Type).Distinct().OrderBy(t => t).ToList(),
                UnmappedCount = unmapped.Count,
                UnmappedStatuses = unmapped.Select(x => x.Card.Status).Distinct().OrderBy(s => s).ToList(),
                DoneDays = days,
                Epics = epics,
                QuickFilters = quickFilters
            };
        }
    }
}
