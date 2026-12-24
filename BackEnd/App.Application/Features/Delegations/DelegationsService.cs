using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Delegations
{
    // ---- What the delegation screens get ------------------------------------------------------

    /// <summary>
    /// A delegation: who acts for whom, and when. The delegates are a list (people, positions, departments; "–" left
    /// out). State is derived (Upcoming, Running, Ended), never stored; CanEnd / CanRemove say what the viewer may do with it.
    /// </summary>
    public record DelegationDto
    {
        public Guid Id { get; set; }
        public Guid FromUserId { get; set; }
        public string FromName { get; set; } = string.Empty;
        /// <summary>The delegates' list as one phrase ("Department: Yazilim, except Umut Sahin").</summary>
        public string ToName { get; set; } = string.Empty;
        public List<FlowAssigneeDto> Delegates { get; set; } = new();
        /// <summary>The viewer is one of the delegates (the list reaches them).</summary>
        public bool IsDelegate { get; set; }
        /// <summary>The first moment the delegate acts (UTC).</summary>
        public DateTime StartDate { get; set; }
        /// <summary>The moment it stops (UTC, exclusive).</summary>
        public DateTime EndDate { get; set; }
        /// <summary>Upcoming, Running or Ended.</summary>
        public string State { get; set; } = string.Empty;
        /// <summary>Running: may be ended now (its days so far stay on record).</summary>
        public bool CanEnd { get; set; }
        /// <summary>Upcoming: may be removed (nothing happened under it yet).</summary>
        public bool CanRemove { get; set; }
    }

    /// <summary>
    /// A task waiting for the viewer, on their delegations page (user decision 2026-11-15): one task can be given to someone
    /// there - a step delegation (IStepDelegationsService), the task stays with both. Delegates: who it was given to so far.
    /// </summary>
    public record DelegationTaskDto
    {
        public Guid StepId { get; set; }
        public long RequestNumber { get; set; }
        public string WorkflowName { get; set; } = string.Empty;
        public string StepName { get; set; } = string.Empty;
        public Guid InitiatorId { get; set; }
        public string InitiatorName { get; set; } = string.Empty;
        public DateTime OpenedAt { get; set; }
        public List<FlowAssigneeDto> Delegates { get; set; } = new();
    }

    /// <summary>A person whose tasks an administrator can delegate.</summary>
    public record DelegationPersonDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? PositionName { get; set; }
    }

    /// <summary>
    /// One delegation screen: the viewer's own (given and received) or, for an administrator, everyone's.
    /// Newest first within Running, Upcoming, Ended.
    /// </summary>
    public record DelegationsDto
    {
        public Guid UserId { get; set; }
        /// <summary>Everyone's delegations (the Administration tab), not only the viewer's.</summary>
        public bool All { get; set; }
        public List<DelegationDto> Delegations { get; set; } = new();
        /// <summary>The viewer's tasks waiting now (Home's list), each to give to someone; empty on everyone's page.</summary>
        public List<DelegationTaskDto> Tasks { get; set; } = new();
        public List<DelegationPersonDto> People { get; set; } = new();
        /// <summary>What the delegates' list can take: people, positions, departments.</summary>
        public List<FlowAssigneeDto> Targets { get; set; } = new();
    }

    /// <summary>
    /// FromUserId null: the viewer delegates their own tasks (only an administrator names someone else).
    /// The dates are moments (the browser turns the chosen days into the start of the first day and the
    /// end of the last one); EndDate is exclusive.
    /// </summary>
    public record CreateDelegationRequest(Guid? FromUserId, List<AssigneeRequest>? Delegates, DateTime StartDate, DateTime EndDate);

    public interface IDelegationsService
    {
        Task<ServiceResult<DelegationsDto>> GetAsync(bool all);
        Task<ServiceResult<DelegationsDto>> CreateAsync(CreateDelegationRequest request, bool all);
        Task<ServiceResult<DelegationsDto>> EndAsync(Guid id, bool all);
        Task<ServiceResult<DelegationsDto>> RemoveAsync(Guid id, bool all);
    }

    /// <summary>
    /// Delegations: a person's tasks can also be done by their delegates while the delegation runs
    /// (AssigneeResolver reads them; all can act). The delegates are a list (user decision 2026-10-07): people,
    /// positions, departments, any left out. The rules live here, for the person's own page and the
    /// administrators' tab alike: one delegation at a time per person (no overlapping periods), a list that reaches
    /// someone besides the person (who is never their own delegate). A delegation is the only record of why someone acted for someone else, so a
    /// started one is never removed: ending it moves its end to now. One not started yet is removed
    /// (IsDeleted = 1, as everywhere). Delegations do not chain.
    /// </summary>
    public class DelegationsService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IDelegationRepository delegationRepository,
        IAssigneeResolver assigneeResolver,
        IAssignmentLists assignmentLists,
        IPermissionResolver permissionResolver,
        App.Application.Features.Dashboard.IDashboardService dashboard,
        IStepDelegationsService stepDelegations,
        IUnitOfWork unitOfWork) : IDelegationsService
    {
        public async Task<ServiceResult<DelegationsDto>> GetAsync(bool all)
        {
            var (viewer, admin) = await ViewerAsync();
            if (viewer is null)
                return Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            if (all && !admin)
                return Fail(Text.Of("delegations.adminSeesAll"), HttpStatusCode.Forbidden);

            var now = DateTime.UtcNow;
            var people = await userRepository.GetAllAsync();
            var users = people.ToDictionary(u => u.Id);
            var positionRows = await positionRepository.GetAllAsync();
            var positions = positionRows.ToDictionary(p => p.Id, p => p.Name);
            var assignees = await assigneeResolver.LoadAsync(now);
            var rows = (await delegationRepository.GetActiveAsync())
                .Where(d => all || d.Fromuserid == viewer.Id || IsDelegate(assignees, d, viewer.Id))
                .ToList();
            return ServiceResult<DelegationsDto>.Success(new DelegationsDto
            {
                UserId = viewer.Id,
                All = all,
                Tasks = all ? [] : await TasksAsync(),
                Delegations = rows
                    .Select(d => ToDto(d, users, assignees, now, viewer.Id, admin))
                    .OrderBy(d => d.State == StateRunning ? 0 : d.State == StateUpcoming ? 1 : 2)
                    .ThenByDescending(d => d.StartDate)
                    .ToList(),
                People = users.Values.Where(u => !u.Isdeleted)
                    .OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                    .Select(u => new DelegationPersonDto
                    {
                        Id = u.Id,
                        Name = FullName(u),
                        PositionName = u.Positionid is Guid p ? positions.GetValueOrDefault(p) : null
                    })
                    .ToList(),
                Targets = assignees.Choices(people, positionRows, await departmentRepository.GetAllAsync(), AssigneeTypes.People)
            });
        }

        // The viewer's waiting tasks, as Home lists them (its order), with who each was given to.
        private async Task<List<DelegationTaskDto>> TasksAsync()
        {
            var waiting = (await dashboard.WaitingAsync()).Data ?? [];
            var delegates = await stepDelegations.DelegatesOfAsync(waiting.Select(w => w.StepId).ToList());
            return waiting.Select(w => new DelegationTaskDto
            {
                StepId = w.StepId,
                RequestNumber = w.RequestNumber,
                WorkflowName = w.WorkflowName,
                StepName = w.StepName,
                InitiatorId = w.InitiatorId,
                InitiatorName = w.InitiatorName,
                OpenedAt = w.CreatedAt,
                Delegates = delegates.GetValueOrDefault(w.StepId) ?? []
            }).ToList();
        }

        public async Task<ServiceResult<DelegationsDto>> CreateAsync(CreateDelegationRequest request, bool all)
        {
            var (viewer, admin) = await ViewerAsync();
            if (viewer is null)
                return Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var fromId = request.FromUserId ?? viewer.Id;
            if (fromId != viewer.Id && !admin)
                return Fail(Text.Of("delegations.ownTasksOnly"), HttpStatusCode.Forbidden);

            var from = await userRepository.GetByIdAsync(fromId);
            if (from is null || from.Isdeleted)
                return Fail(Text.Of("delegations.chooseWhose"));
            var (delegates, listProblem) = await assignmentLists.ReplaceAsync(null, request.Delegates, AssigneeTypes.People,
                Text.Of("delegations.delegateTargets"));
            if (listProblem is not null)
                return Fail(listProblem);
            if (delegates is null)
                return Fail(Text.Of("delegations.chooseDelegate"));
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            if (!assignees.PeopleOf(delegates.Assignees.ToList()).Any(u => u.Id != from.Id))
                return Fail(Text.Of("delegations.ownDelegate", new { name = FullName(from) }));

            var start = AsUtc(request.StartDate);
            var end = AsUtc(request.EndDate);
            var now = DateTime.UtcNow;
            if (end <= start)
                return Fail(Text.Of("delegations.lastDayBeforeFirst"));
            if (end <= now)
                return Fail(Text.Of("delegations.alreadyOver"));
            // A delegation begun in the past would claim days that are gone; today is the earliest.
            if (start < now.AddDays(-1))
                return Fail(Text.Of("delegations.firstDayPast"));

            var overlapping = (await delegationRepository.GetActiveAsync())
                .FirstOrDefault(d => d.Fromuserid == from.Id && d.Startdate < end && start < d.Enddate);
            if (overlapping is not null)
                return Fail(Text.Of("delegations.overlaps", new { name = FullName(from), delegates = NamesOf(assignees, overlapping) }));

            await delegationRepository.AddAsync(new Delegation
            {
                Id = Guid.NewGuid(),
                Fromuserid = from.Id,
                Assignment = delegates,
                Startdate = start,
                Enddate = end,
                Isdeleted = false,
                Createdat = now
            });
            await unitOfWork.SaveChangesAsync();
            return await GetAsync(all);
        }

        public async Task<ServiceResult<DelegationsDto>> EndAsync(Guid id, bool all)
        {
            var (delegation, problem) = await ChangeableAsync(id);
            if (problem is not null)
                return problem;
            var now = DateTime.UtcNow;
            if (StateOf(delegation!, now) != StateRunning)
                return Fail(delegation!.Startdate > now ? Text.Of("delegations.notStartedYet") : Text.Of("delegations.alreadyEnded"));
            delegation!.Enddate = now;
            delegationRepository.Update(delegation);
            await unitOfWork.SaveChangesAsync();
            return await GetAsync(all);
        }

        public async Task<ServiceResult<DelegationsDto>> RemoveAsync(Guid id, bool all)
        {
            var (delegation, problem) = await ChangeableAsync(id);
            if (problem is not null)
                return problem;
            if (StateOf(delegation!, DateTime.UtcNow) != StateUpcoming)
                return Fail(Text.Of("delegations.startedStays"));
            delegation!.Isdeleted = true;
            delegationRepository.Update(delegation);
            await unitOfWork.SaveChangesAsync();
            return await GetAsync(all);
        }

        // ---- Rules -----------------------------------------------------------------------------

        private const string StateUpcoming = "Upcoming";
        private const string StateRunning = "Running";
        private const string StateEnded = "Ended";

        private static string StateOf(Delegation d, DateTime now) =>
            now < d.Startdate ? StateUpcoming : now < d.Enddate ? StateRunning : StateEnded;

        // The list reaches the person (and it is not their own delegation: nobody is their own delegate).
        private static bool IsDelegate(Assignees assignees, Delegation d, Guid userId) =>
            d.Fromuserid != userId && assignees.PeopleOf(d.Delegates).Any(u => u.Id == userId);

        // The delegates' list as one phrase: its rows as the designer names them, left-out ones last.
        private static string NamesOf(Assignees assignees, Delegation d) =>
            string.Join(", ", d.Delegates.OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(assignees.LabelOf));

        // The person who delegated, or an administrator, may end or remove a delegation.
        private static bool CanChange(Delegation d, Guid viewerId, bool admin) => admin || d.Fromuserid == viewerId;

        private async Task<(Delegation? Delegation, ServiceResult<DelegationsDto>? Problem)> ChangeableAsync(Guid id)
        {
            var (viewer, admin) = await ViewerAsync();
            if (viewer is null)
                return (null, Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            var delegation = await delegationRepository.GetByIdAsync(id);
            if (delegation is null || delegation.Isdeleted)
                return (null, Fail(Text.Of("delegations.notFound"), HttpStatusCode.NotFound));
            if (!CanChange(delegation, viewer.Id, admin))
                return (null, Fail(Text.Of("delegations.notYours"), HttpStatusCode.Forbidden));
            return (delegation, null);
        }

        private async Task<(User? Viewer, bool Admin)> ViewerAsync()
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            if (user is null || user.Isdeleted)
                return (null, false);
            return (user, (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin));
        }

        private static DelegationDto ToDto(Delegation d, IReadOnlyDictionary<Guid, User> users, Assignees assignees, DateTime now, Guid viewerId, bool admin)
        {
            var state = StateOf(d, now);
            var canChange = CanChange(d, viewerId, admin);
            return new DelegationDto
            {
                Id = d.Id,
                FromUserId = d.Fromuserid,
                FromName = users.TryGetValue(d.Fromuserid, out var from) ? FullName(from) : string.Empty,
                ToName = NamesOf(assignees, d),
                Delegates = d.Delegates.OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(assignees.Target).ToList(),
                IsDelegate = IsDelegate(assignees, d, viewerId),
                StartDate = AsUtc(d.Startdate),
                EndDate = AsUtc(d.Enddate),
                State = state,
                CanEnd = canChange && state == StateRunning,
                CanRemove = canChange && state == StateUpcoming
            };
        }

        private static string FullName(User user) => $"{user.Firstname} {user.Lastname}";

        // Stored as UTC; read back as Unspecified (the JSON then carries 'Z'), sent as UTC or local.
        private static DateTime AsUtc(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        private static ServiceResult<DelegationsDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<DelegationsDto>.Fail(message, status);
    }
}
