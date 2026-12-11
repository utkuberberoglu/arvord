using App.Application.Contracts.Persistence;
using App.Application.Features.Caching;
using App.Application.Features.Engine;
using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Assignments
{
    /// <summary>
    /// The one place that answers "who can act on this step": the assignment rules of a template
    /// step (its assignment's Assignees, one row per target) are resolved against the organization at the moment
    /// of asking, plus the people that running step was delegated to (its delegation list), plus the delegates of all
    /// of them while their delegation runs (the people themselves still can act). Every list is an assignment. Both directions use it: the home
    /// screen's pending work (can this user act?) and the flow view (who is it waiting for?).
    /// </summary>
    public interface IAssigneeResolver
    {
        /// <summary>Loads the organization, today's delegations and the people added to waiting steps, once for several steps.</summary>
        Task<Assignees> LoadAsync(DateTime utcNow);
    }

    public class AssigneeResolver(
        IOrganizationRows organization,
        IDelegationRepository delegationRepository,
        IGenericRepository<WorkflowStep> stepRepository,
        IGenericRepository<Assignee> assigneeRepository) : IAssigneeResolver
    {
        public async Task<Assignees> LoadAsync(DateTime utcNow)
        {
            var delegations = (await delegationRepository.GetActiveAsync())
                .Where(d => d.Startdate <= utcNow && utcNow < d.Enddate)
                .ToList();
            // Only waiting steps can be acted on: the lists they were delegated to.
            var lists = stepRepository.Where(s => s.Workflowstepactionid == null && s.Delegationassignmentid != null)
                .Select(s => new { s.Id, ListId = s.Delegationassignmentid!.Value })
                .ToList();
            var listIds = lists.Select(l => l.ListId).ToList();
            List<Assignee> rows = listIds.Count == 0 ? [] : assigneeRepository.Where(a => listIds.Contains(a.Assignmentid)).ToList();
            var added = lists.ToDictionary(l => l.Id, l => (IReadOnlyList<Assignee>)rows.Where(r => r.Assignmentid == l.ListId).ToList());
            // The organization is the shared copy (read again after it changes): every Home, task and badge used to read all
            // of it, tracked, on every request.
            var org = await organization.GetAsync();
            return new Assignees(org.Users, org.Positions, org.Departments, delegations, added);
        }
    }

    /// <summary>
    /// A person who can act on a step; OnBehalfOf is set when they act as someone's delegate, Delegated when the running step was
    /// delegated to them (its delegation list; not one of the design's targets).
    /// </summary>
    public record AssignedPerson(User User, Position? Position, User? OnBehalfOf, bool Delegated = false)
    {
        /// <summary>How a person a step waits on is named, the one place: "Ali Yilmaz", "… (for Ayse Kaya)", "… (delegated)".</summary>
        public string Label => OnBehalfOf is not null ? Text.Of("assignments.forPerson", new { name = Full(User), other = Full(OnBehalfOf) })
            : Delegated ? Text.Of("assignments.delegatedPerson", new { name = Full(User) }) : Full(User);

        private static string Full(User user) => $"{user.Firstname} {user.Lastname}";
    }

    /// <summary>
    /// Who can act on a step. Problem is a sentence for the user when nobody can (the step would wait
    /// forever), null otherwise. A step without an assignment rule (Start, End) needs nobody.
    /// </summary>
    public record AssigneeResolution(IReadOnlyList<AssignedPerson> People, string? Problem)
    {
        public static readonly AssigneeResolution NotNeeded = new([], null);

        public bool CanAct(Guid userId) => People.Any(p => p.User.Id == userId);

        /// <summary>Why nobody can act, as a sentence for people; null when someone can.</summary>
        public string? NobodyReason => People.Count > 0 ? null
            : string.IsNullOrWhiteSpace(Problem) ? Text.Of("assignments.nobodyCanAct") : Problem;
    }

    /// <summary>The organization at one moment, with the assignment rules applied to it.</summary>
    public sealed class Assignees(List<User> users, List<Position> positions, List<Department> departments, List<Delegation> delegations,
        IReadOnlyDictionary<Guid, IReadOnlyList<Assignee>> added)
    {
        /// <summary>The organization alone, for lists that are not steps (permission rules): nobody stands in for anyone.</summary>
        public static Assignees OrganizationOnly(List<User> users, List<Position> positions, List<Department> departments) =>
            new(users, positions, departments, [], new Dictionary<Guid, IReadOnlyList<Assignee>>());

        /// <summary>The people a list reaches today (the included rows' people less the left-out rows'); no requester-based rows.</summary>
        public IReadOnlyList<User> PeopleOf(IReadOnlyList<Assignee> list) => Reach(list, Guid.Empty).People;

        /// <summary>
        /// The step must be loaded with its assignment (Assignment.Assignees). row: the running step (its WorkflowSteps
        /// Id) when there is one - the people added to it can act too.
        /// </summary>
        public AssigneeResolution Resolve(TemplateWorkflowStep step, Guid initiatorUserId, Guid? row = null)
        {
            var targets = TargetsOf(step);
            var extra = row is Guid id && added.TryGetValue(id, out var list) ? Reach(list, initiatorUserId).People : [];
            if (targets.Count == 0 && extra.Count == 0)
                return AssigneeResolution.NotNeeded;

            // Every target on its own; the step goes to all the people they reach together, less the ones left out.
            var (people, problems) = Reach(targets, initiatorUserId);
            if (people.Count == 0 && extra.Count == 0)
                return new AssigneeResolution([], string.Join(" ", problems));

            // The people added to the running step, then the delegates of everyone found, while their delegation runs.
            var found = people.Select(u => new AssignedPerson(u, PositionOf(u), null)).ToList();
            found.AddRange(extra.Where(u => found.All(a => a.User.Id != u.Id)).Select(u => new AssignedPerson(u, PositionOf(u), null, Delegated: true)));
            var ids = found.Select(a => a.User.Id).ToHashSet();
            // A delegation's list may reach the person themselves (their own department): they are not their own delegate.
            foreach (var delegation in delegations.Where(d => ids.Contains(d.Fromuserid)))
            {
                var from = users.First(u => u.Id == delegation.Fromuserid);
                foreach (var stand in PeopleOf(delegation.Delegates).Where(u => u.Id != from.Id && found.All(a => a.User.Id != u.Id)).ToList())
                    found.Add(new AssignedPerson(stand, PositionOf(stand), from));
            }
            return new AssigneeResolution(found, null);
        }

        /// <summary>
        /// Who may start the process: the start step's list (the live design; user decision 2026-10-04) - Everyone,
        /// departments, positions, people - less the ones left out. The start's rows say only this: reached again by
        /// a path, the start goes to the requester (TargetsOf).
        /// </summary>
        public bool CanStart(TemplateWorkflowStep start, Guid userId) =>
            Reach(start.Assignees, Guid.Empty).People.Any(u => u.Id == userId);

        /// <summary>How many people may start the process today (the designer's check: none is an error).</summary>
        public int StartersOf(TemplateWorkflowStep start) =>
            Reach(start.Assignees, Guid.Empty).People.Count;

        /// <summary>
        /// Whether viewer's position is above one of these people's in the management chain (ManagerPositionId, all the
        /// way up): a process is seen by its participants and everyone above them (RequestAccess).
        /// </summary>
        public bool IsAbove(Guid viewerUserId, IEnumerable<Guid> userIds)
        {
            if (Active(viewerUserId)?.Positionid is not Guid viewerPosition)
                return false;
            return userIds.Any(id => Chain(users.FirstOrDefault(u => u.Id == id)?.Positionid).Contains(viewerPosition));
        }

        /// <summary>The people under viewer in the management chain, and viewer: whose processes they see.</summary>
        public IReadOnlySet<Guid> TeamOf(Guid viewerUserId)
        {
            var team = new HashSet<Guid> { viewerUserId };
            if (Active(viewerUserId)?.Positionid is Guid viewerPosition)
                team.UnionWith(users.Where(u => !u.Isdeleted && Chain(u.Positionid).Contains(viewerPosition)).Select(u => u.Id));
            return team;
        }

        // The positions above one (its manager, theirs, … up to the top), never looping.
        private HashSet<Guid> Chain(Guid? positionId)
        {
            var above = new HashSet<Guid>();
            var current = positions.FirstOrDefault(p => p.Id == positionId)?.Managerpositionid;
            while (current is Guid id && above.Add(id))
                current = positions.FirstOrDefault(p => p.Id == id)?.Managerpositionid;
            return above;
        }

        /// <summary>
        /// The people who watch a step (its watcher list, less the ones left out; user decision 2026-10-07): they cannot
        /// act on it, they follow it. Requester-based targets need the process's initiator.
        /// </summary>
        public IReadOnlyList<User> WatchersOf(TemplateWorkflowStep step, Guid initiatorUserId) =>
            step.Watchers.Count == 0 ? [] : Reach(step.Watchers, initiatorUserId).People;

        /// <summary>
        /// The row of a list that decides for one person (a permission rule; user decision 2026-10-07): a left-out row
        /// that reaches them - denied, always - else an included one, else null (the list does not name them). The most
        /// specific row is the one shown: the person, their position, their department, a department above them with its
        /// sub-departments, everyone.
        /// </summary>
        public Assignee? DecidingRow(IReadOnlyList<Assignee> list, Guid userId)
        {
            var reaching = list.Where(r => Resolve(r, Guid.Empty).Item1?.Any(u => u.Id == userId) == true)
                .OrderBy(r => r.Assigneetype switch { "User" => 0, "Position" => 1, "Department" => 2, "DepartmentTree" => 3, _ => 4 }).ToList();
            return reaching.FirstOrDefault(r => r.Isexcluded) ?? reaching.FirstOrDefault();
        }

        // The people the included targets reach, less the ones the excluded targets reach; why a target reached nobody.
        // Both lists of a step are assignments: who does it and who watches it.
        private (List<User> People, List<string> Problems) Reach(IReadOnlyList<Assignee> targets, Guid initiatorUserId)
        {
            var people = new List<User>();
            var problems = new List<string>();
            foreach (var target in targets.Where(t => !t.Isexcluded))
            {
                var (reached, problem) = Resolve(target, initiatorUserId);
                if (reached is not null)
                    people.AddRange(reached.Where(u => people.All(p => p.Id != u.Id)));
                else if (problem is not null)
                    problems.Add(problem);
            }
            var leftOut = targets.Where(t => t.Isexcluded).SelectMany(t => Resolve(t, initiatorUserId).Item1 ?? []).Select(u => u.Id).ToHashSet();
            people.RemoveAll(u => leftOut.Contains(u.Id));
            return (people, problems);
        }

        /// <summary>
        /// A step's targets: its assignment rows, except the start, which is the requester's step (reached
        /// again by a path, it goes back to them). The one place for it: who can act and how it is shown.
        /// </summary>
        public static IReadOnlyList<Assignee> TargetsOf(TemplateWorkflowStep step) =>
            step.Steptype == WorkflowStepTypes.Start
                ? [new Assignee { Assigneetype = "Initiator" }]
                : step.Assignees;

        /// <summary>
        /// Designer check of one target: why it reaches nobody today, or null. Targets that depend on
        /// the requester are known only when a process runs, so they are not judged here.
        /// </summary>
        public string? ProblemOf(Assignee target) =>
            target.Assigneetype is "Initiator" or "InitiatorManager" ? null : Resolve(target, Guid.Empty).Item2;

        private (List<User>?, string?) Resolve(Assignee target, Guid initiatorUserId) => target.Assigneetype switch
        {
            "User" => ChosenUser(target.Userid),
            "Position" => Holders(target.Positionid, Text.Of("assignments.noPositionForStep")),
            "Department" => Members(target.Departmentid),
            "DepartmentTree" => Members(target.Departmentid, withSubDepartments: true),
            "DepartmentManager" => DepartmentManager(target.Departmentid),
            "InitiatorManager" => InitiatorManager(initiatorUserId),
            "Initiator" => Initiator(initiatorUserId),
            "Everyone" => (users.Where(u => !u.Isdeleted).ToList(), null),
            _ => (null, Text.Of("assignments.unknownType", new { type = target.Assigneetype }))
        };

        // ---- The rules, one per assignee type --------------------------------------------------------

        private (List<User>?, string?) ChosenUser(Guid? userId)
        {
            if (userId is null)
                return (null, Text.Of("assignments.noPersonChosen"));
            var user = users.FirstOrDefault(u => u.Id == userId);
            if (user is { Isdeleted: false })
                return (new List<User> { user }, null);
            return (null, user is null ? Text.Of("assignments.chosenPersonDeleted") : Text.Of("assignments.chosenPersonNamedDeleted", new { name = Name(user) }));
        }

        private (List<User>?, string?) Holders(Guid? positionId, string noPosition)
        {
            var position = positions.FirstOrDefault(p => p.Id == positionId);
            if (position is null)
                return (null, noPosition);
            if (position.Isdeleted)
                return (null, Text.Of("assignments.positionDeleted", new { name = position.Name }));
            var holders = users.Where(u => !u.Isdeleted && u.Positionid == position.Id).ToList();
            if (holders.Count > 0)
                return (holders, null);
            return (null, Text.Of("assignments.positionEmpty", new { name = position.Name }));
        }

        // The department's people; with its sub-departments, the people of every department below it too.
        private (List<User>?, string?) Members(Guid? departmentId, bool withSubDepartments = false)
        {
            var department = departments.FirstOrDefault(d => d.Id == departmentId);
            if (department is null)
                return (null, Text.Of("assignments.noDepartmentChosen"));
            if (department.Isdeleted)
                return (null, Text.Of("assignments.departmentDeleted", new { name = department.Name }));
            var covered = withSubDepartments ? Below(department.Id) : [department.Id];
            var members = users.Where(u => !u.Isdeleted && PositionOf(u)?.Departmentid is Guid d && covered.Contains(d)).ToList();
            if (members.Count > 0)
                return (members, null);
            return (null, withSubDepartments ? Text.Of("assignments.departmentTreeEmpty", new { name = department.Name }) : Text.Of("assignments.departmentEmpty", new { name = department.Name }));
        }

        /// <summary>The department and every active department below it (ParentDepartmentId).</summary>
        public HashSet<Guid> Below(Guid departmentId)
        {
            var found = new HashSet<Guid> { departmentId };
            var next = new Queue<Guid>([departmentId]);
            while (next.TryDequeue(out var parent))
                foreach (var child in departments.Where(d => !d.Isdeleted && d.Parentdepartmentid == parent))
                    if (found.Add(child.Id))
                        next.Enqueue(child.Id);
            return found;
        }

        private (List<User>?, string?) DepartmentManager(Guid? departmentId)
        {
            var department = departments.FirstOrDefault(d => d.Id == departmentId);
            if (department is null)
                return (null, Text.Of("assignments.noDepartmentChosen"));
            if (department.Isdeleted)
                return (null, Text.Of("assignments.departmentDeleted", new { name = department.Name }));
            var manager = Active(department.Manageruserid);
            if (manager is not null)
                return (new List<User> { manager }, null);
            return (null, Text.Of("assignments.departmentNoManager", new { name = department.Name }));
        }

        // The people in the position the requester's position reports to.
        private (List<User>?, string?) InitiatorManager(Guid initiatorUserId)
        {
            var initiator = users.FirstOrDefault(u => u.Id == initiatorUserId);
            var position = initiator is null ? null : PositionOf(initiator);
            if (position is null)
                return (null, Text.Of("assignments.initiatorNoPosition"));
            if (position.Managerpositionid is null)
                return (null, Text.Of("assignments.initiatorPositionTop", new { name = position.Name }));
            return Holders(position.Managerpositionid, Text.Of("assignments.noPositionForManager"));
        }

        private (List<User>?, string?) Initiator(Guid initiatorUserId)
        {
            var initiator = Active(initiatorUserId);
            if (initiator is not null)
                return (new List<User> { initiator }, null);
            return (null, Text.Of("assignments.initiatorDeleted"));
        }

        /// <summary>A target's own name (the person, position or department; the requester-based ones by role).</summary>
        public string NameOf(string type, Guid? userId, Guid? positionId, Guid? departmentId) => type switch
        {
            "User" => users.FirstOrDefault(u => u.Id == userId) is User user ? Name(user) : Text.Of("permissions.deletedPerson"),
            "Position" => positions.FirstOrDefault(p => p.Id == positionId)?.Name ?? Text.Of("permissions.deletedPosition"),
            "Department" or "DepartmentTree" or "DepartmentManager" => departments.FirstOrDefault(d => d.Id == departmentId)?.Name ?? Text.Of("permissions.deletedDepartment"),
            "InitiatorManager" => Text.Of("assignments.initiatorManager"),
            "Initiator" => Text.Of("assignments.initiator"),
            "Everyone" => "Everyone",
            _ => type
        };

        /// <summary>A target as one phrase (flow view, cards); the one place for it.</summary>
        public string LabelOf(string type, Guid? userId, Guid? positionId, Guid? departmentId)
        {
            var name = NameOf(type, userId, positionId, departmentId);
            return type switch
            {
                "Position" => Text.Of("assignments.positionLabel", new { name }),
                "Department" => Text.Of("assignments.departmentLabel", new { name }),
                "DepartmentTree" => Text.Of("assignments.departmentTreeLabel", new { name }),
                "DepartmentManager" => Text.Of("assignments.managerLabel", new { name }),
                _ => name
            };
        }

        /// <summary>A list's row as one phrase; a denied one reads "except …" ("Department: Yazilim, except Umut Sahin").</summary>
        public string LabelOf(Assignee target) =>
            target.Isexcluded
                ? Text.Of("assignments.except", new { label = LabelOf(target.Assigneetype, target.Userid, target.Positionid, target.Departmentid) })
                : LabelOf(target.Assigneetype, target.Userid, target.Positionid, target.Departmentid);

        private User? Active(Guid? userId) => users.FirstOrDefault(u => u.Id == userId && !u.Isdeleted);

        private Position? PositionOf(User user) => positions.FirstOrDefault(p => p.Id == user.Positionid && !p.Isdeleted);

        private static string Name(User user) => $"{user.Firstname} {user.Lastname}";
    }
}
