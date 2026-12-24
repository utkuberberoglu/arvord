using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Access
{
    /// <summary>
    /// The permission codes the code checks. The Permissions table holds the same codes (the database's first migration inserts the
    /// general rules); a code used here must exist there. What each one is called and whether it can be given per
    /// process: <see cref="PermissionCatalog"/>.
    /// </summary>
    public static class PermissionCodes
    {
        /// <summary>
        /// Administration (every administration page); an administrator has every permission. Given to one position
        /// only, Administrator (user decision 2026-10-04): whoever sits in it is an administrator.
        /// </summary>
        public const string Admin = "admin";
        /// <summary>Design a process (per process, or the general rule, which also lets one create processes).</summary>
        public const string WorkflowDesign = "workflow.design";
        // Work tracking (user decision 2026-10-13): per project, or the general rule every project without its own follows.
        // Each covers the ones before it (admin ⊃ work ⊃ browse); that chain and the project's lead are ProjectAccess's.
        /// <summary>See a project and its tickets.</summary>
        public const string ProjectBrowse = "project.browse";
        /// <summary>Open, edit and move tickets, comment.</summary>
        public const string ProjectWork = "project.work";
        /// <summary>Administer a project (its types, workflows, board, access); the general rule also lets one create projects.</summary>
        public const string ProjectAdmin = "project.admin";
    }

    /// <summary>What a permission is about: administration, what one may do with a process, or with a project.</summary>
    public enum PermissionScope
    {
        Process,
        Administration,
        Project
    }

    /// <summary>A permission as people read it (in the call's language, Texts; the one place for its name and what it allows).</summary>
    public sealed record PermissionInfo(string Code, string Label, PermissionScope Scope, string Description);

    /// <summary>
    /// The permissions the product knows, in the order the Permissions screen shows them. The general rules in the
    /// database (the first migration's rows, Engines/BaselineSql.cs, and later migrations) are the same codes; start-up checks the two agree.
    /// </summary>
    public static class PermissionCatalog
    {
        // Who may start a process is its start step's list, who sees it its participants and their managers: neither
        // is a permission (user decision 2026-10-04).
        public static IReadOnlyList<PermissionInfo> All =>
        [
            new(PermissionCodes.Admin, Text.Of("permissions.adminLabel"), PermissionScope.Administration,
                Text.Of("permissions.adminAbout")),
            // "Design access": the permission to use the designer on a process (Sally, 2026-10-05).
            new(PermissionCodes.WorkflowDesign, Text.Of("permissions.designLabel"), PermissionScope.Process,
                Text.Of("permissions.designAbout")),
            new(PermissionCodes.ProjectBrowse, Text.Of("permissions.browseLabel"), PermissionScope.Project,
                Text.Of("permissions.browseAbout")),
            new(PermissionCodes.ProjectWork, Text.Of("permissions.workLabel"), PermissionScope.Project,
                Text.Of("permissions.workAbout")),
            new(PermissionCodes.ProjectAdmin, Text.Of("permissions.administerLabel"), PermissionScope.Project,
                Text.Of("permissions.administerAbout")),
        ];

        public static PermissionInfo? Of(string code) => All.FirstOrDefault(p => p.Code == code);
    }

    /// <summary>Who is calling. Until sign-in exists the browser sends the chosen user; only the implementation changes then.</summary>
    public interface ICurrentUser
    {
        Guid? UserId { get; }
    }

    /// <summary>
    /// The one place that answers "does this person have this permission". There are no roles. A permission is a
    /// rule (a Permissions row): its code, optionally for one process; who has it is the rule's assignment (user
    /// decision 2026-10-07) - people, positions and departments, resolved like every other list (Assignees). A
    /// left-out row denies, always; nobody has it but the ones the list reaches. A department covers the people
    /// whose position is in it, not its sub-departments. A process without its own rule follows the general rule
    /// (the two never mix). Administrators have every permission. Deleted people have none.
    /// </summary>
    public interface IPermissionResolver
    {
        Task<Grants> LoadAsync();
    }

    public class PermissionResolver(
        IPermissionRepository permissionRepository,
        App.Application.Features.Caching.IOrganizationRows organization) : IPermissionResolver
    {
        // The organization is the shared copy (read again after it changes; within a save's transaction the saving request
        // reads its own changes): the permission rules ask it on most requests.
        public async Task<Grants> LoadAsync()
        {
            var org = await organization.GetAsync();
            return new(await permissionRepository.GetRulesAsync(), Assignees.OrganizationOnly(org.Users, org.Positions, org.Departments));
        }
    }

    /// <summary>Where a person's answer came from (the Permissions screen's "Check a person").</summary>
    public enum PermissionSource
    {
        Administrator,
        User,
        Position,
        Department,
        Everyone,
        Default,
        NoRule,
        Inactive
    }

    /// <summary>The answer and why: the rule used (the process's or project's own, or the general one) and the row that decided (null: none).</summary>
    public sealed record PermissionDecision(bool Allowed, PermissionSource Source, Permission? Rule, Assignee? Row = null);

    /// <summary>Every rule (with its assignment) and the organization at one moment.</summary>
    public sealed class Grants(List<Permission> rules, Assignees organization)
    {
        /// <summary>Whether a rule is a general one: for no process and no project.</summary>
        public static bool IsGeneral(Permission rule) => rule.Templateworkflowid == null && rule.Projectid == null;

        /// <summary>The general rule of a code.</summary>
        public Permission? Find(string code) => rules.FirstOrDefault(p => p.Code == code && IsGeneral(p));

        /// <summary>The process's own rule, or null when it follows the general rule.</summary>
        public Permission? OwnRule(string code, Guid processId) =>
            rules.FirstOrDefault(p => p.Code == code && p.Templateworkflowid == processId);

        /// <summary>The rule that decides: the process's own when it has one, else the general rule.</summary>
        public Permission? RuleOf(string code, Guid? processId) =>
            (processId is Guid id ? OwnRule(code, id) : null) ?? Find(code);

        /// <summary>The project's own rule (work tracking), or null when it follows the general rule.</summary>
        public Permission? OwnProjectRule(string code, Guid projectId) =>
            rules.FirstOrDefault(p => p.Code == code && p.Projectid == projectId);

        public bool Has(User user, string code, Guid? processId = null) => Explain(user, code, processId).Allowed;

        public PermissionDecision Explain(User user, string code, Guid? processId = null) =>
            Decide(user, code, RuleOf(code, processId));

        /// <summary>
        /// Whether the person has a project permission in that project: by the project's own rule when it has one, else
        /// by the general rule (the two never mix). What the codes cover and the project's lead: ProjectAccess.
        /// </summary>
        public bool HasInProject(User user, string code, Guid projectId) => ExplainInProject(user, code, projectId).Allowed;

        /// <summary>HasInProject, with why (the Permissions screen's "Check a person").</summary>
        public PermissionDecision ExplainInProject(User user, string code, Guid projectId) =>
            Decide(user, code, OwnProjectRule(code, projectId) ?? Find(code));

        /// <summary>The Administrator position: the one the admin rule is given to (null before setup).</summary>
        public Guid? AdminPositionId =>
            Find(PermissionCodes.Admin)?.Assignees.FirstOrDefault(a => a.Assigneetype == "Position" && !a.Isexcluded)?.Positionid;

        /// <summary>
        /// Whether a list that narrows something down lets the person (a ticket move's "who", 2026-12-10): no list rows -
        /// everyone; an administrator always (an administrator has every permission); else the row that decides, a denied
        /// one winning (DecidingRow). A removed person: never.
        /// </summary>
        public bool Lets(User user, IReadOnlyList<Assignee> list) =>
            !user.Isdeleted && (list.Count == 0
                || (Find(PermissionCodes.Admin) is { } admin && Decide(user, admin).Allowed)
                || organization.DecidingRow(list, user.Id) is { Isexcluded: false });

        /// <summary>The general codes the person has (the menu).</summary>
        public List<string> CodesOf(User user) =>
            rules.Where(p => IsGeneral(p) && Has(user, p.Code)).Select(p => p.Code).OrderBy(c => c).ToList();

        // ---- Deciding one rule ---------------------------------------------------------------

        // Deleted people have nothing; administrators have everything; else the rule that applies, if any.
        private PermissionDecision Decide(User user, string code, Permission? rule)
        {
            if (user.Isdeleted)
                return new(false, PermissionSource.Inactive, null);
            if (code != PermissionCodes.Admin && Find(PermissionCodes.Admin) is { } admin && Decide(user, admin).Allowed)
                return new(true, PermissionSource.Administrator, admin);
            return rule is not null ? Decide(user, rule) : new(false, PermissionSource.NoRule, null);
        }

        private PermissionDecision Decide(User user, Permission rule) =>
            organization.DecidingRow(rule.Assignees, user.Id) is { } row
                ? new(!row.Isexcluded, row.Assigneetype switch
                    {
                        "User" => PermissionSource.User,
                        "Position" => PermissionSource.Position,
                        "Everyone" => PermissionSource.Everyone,
                        _ => PermissionSource.Department
                    }, rule, row)
                : new(false, PermissionSource.Default, rule);
    }
}
