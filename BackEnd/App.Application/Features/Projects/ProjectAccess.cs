using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// What a person may do in a project: see it, work in it, administer it (each covers the ones before it) and, in detail,
    /// the TicketPermissions they have there (Allowed; 2026-11-06).
    /// </summary>
    public sealed record ProjectRights(bool CanBrowse, bool CanWork, bool CanAdmin, IReadOnlySet<string>? Allowed = null)
    {
        public static readonly ProjectRights None = new(false, false, false);

        /// <summary>Whether they may do this one thing (a TicketPermissions code).</summary>
        public bool May(string code) => Allowed?.Contains(code) ?? false;
    }

    /// <summary>The project a screen is about and what the caller may do in it (the header every project page shows).</summary>
    public record ProjectHeaderDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>May open, edit and move tickets and comment.</summary>
        public bool CanWork { get; set; }
        /// <summary>May change the project's settings and delete tickets.</summary>
        public bool CanAdmin { get; set; }
        /// <summary>What it has turned on (Backlog, Sprints, Estimation): the pages and fields a screen shows.</summary>
        public List<string> Features { get; set; } = new();
        /// <summary>Its colour (ProjectTones; null: the product's own).</summary>
        public string? Tone { get; set; }
        /// <summary>Archived: read only (CanWork and CanAdmin are false).</summary>
        public bool IsArchived { get; set; }
        /// <summary>It uses its own setup (its administrators change its types, workflows and fields); else it shares a company setup.</summary>
        public bool IsIndependent { get; set; }
        /// <summary>The detailed permissions the caller has in it (TicketPermissions codes): the screens show what they may do.</summary>
        public List<string> Allowed { get; set; } = new();
    }

    /// <summary>A person's name as the work tracker shows it. (A person to choose is the product's PersonOptionDto: Id and name.)</summary>
    public static class PersonName
    {
        public static string Of(User user) => $"{user.Firstname} {user.Lastname}".Trim();
        public static string Of(string? first, string? last) => $"{first} {last}".Trim();
    }

    /// <summary>
    /// The one place that answers "what may this person do in this project" (user decision 2026-10-13). Three
    /// permission codes, each covering the ones before it: project.admin ⊃ project.work ⊃ project.browse. A project
    /// follows its own rule for a code when it has one, else the general rule (Grants.HasInProject). The project's lead
    /// administers it without a rule (derived, not stored); administrators may do everything. A deleted person: nothing.
    /// The general project.admin rule also lets one create projects. An archived project is read only: whoever may browse
    /// it still does; nobody works in it or changes it - but whoever administers it may bring it back (MayUnarchive).
    /// Someone who cannot browse a project has no detailed permission in it, whatever rule names them (2026-11-11).
    /// </summary>
    public interface IProjectAccess
    {
        /// <summary>Who is calling (null: nobody chosen, or a deleted person).</summary>
        Task<User?> CallerAsync();

        ProjectRights RightsOf(Grants grants, User user, Project project);

        /// <summary>Whether the person administers the project as if it were not archived: may archive it, or bring it back.</summary>
        bool MayUnarchive(Grants grants, User user, Project project);

        /// <summary>What the project has turned on (ProjectFeatureRules).</summary>
        HashSet<ProjectFeatureKind> FeaturesOf(Guid projectId);

        /// <summary>Whether the person may create a project.</summary>
        bool CanCreate(Grants grants, User user);

        /// <summary>
        /// The project with that code, or that once had it (a former code: old keys and links still open); not a deleted
        /// one; null: none. Its current code is project.Code.
        /// </summary>
        Project? Find(string? code);

        /// <summary>
        /// The ticket a key names (ERP-12) and its project as it is now: the project by its code or a former code, the ticket
        /// by its number there - or by a key it had before it moved (ProjectTicketFormerKeys). Not a deleted one; null: none.
        /// The one place a key is read; the ticket's current key is TicketKeys.Of(project.Code, ticket.Number).
        /// </summary>
        (Project Project, ProjectTicket Ticket)? FindTicket(string? key);

        /// <summary>Whether a (normalized) code is some project's code now or before - but the given project's own former code.</summary>
        Task<bool> IsCodeTakenAsync(string code, Guid? projectId);

        /// <summary>The projects the person administers (not deleted), by name.</summary>
        Task<List<Project>> AdministeredByAsync(Grants grants, User user);

        /// <summary>The people who may work in the project (who a ticket can be given to), by name.</summary>
        List<User> WorkersOf(Grants grants, Project project, IEnumerable<User> users);

        ProjectHeaderDto HeaderOf(Project project, ProjectRights rights);
    }

    public class ProjectAccess(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectFormerCode> formerCodeRepository,
        IGenericRepository<ProjectFeature> featureRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectTicketFormerKey> formerKeyRepository) : IProjectAccess
    {
        public async Task<User?> CallerAsync() =>
            currentUser.UserId is Guid id && await userRepository.GetByIdAsync(id) is { Isdeleted: false } user ? user : null;

        public ProjectRights RightsOf(Grants grants, User user, Project project)
        {
            var rights = AsIs(grants, user, project);
            // Archived: read only. Who cannot browse it may do nothing there, though a detailed rule (Everyone) names them.
            if (project.Isarchived || !rights.CanBrowse)
                return rights with { CanWork = false, CanAdmin = false, Allowed = new HashSet<string>() };
            // Each detailed permission: the lead may do everything; a rule written for it (the project's own, else the general
            // one) decides; none written: its base right.
            var lead = project.Leaduserid == user.Id && !user.Isdeleted;
            var allowed = new HashSet<string>();
            foreach (var permission in TicketPermissions.All)
            {
                var written = grants.OwnProjectRule(permission.Code, project.Id) ?? grants.Find(permission.Code);
                var has = lead
                    || (written is not null
                        ? grants.ExplainInProject(user, permission.Code, project.Id).Allowed
                        : permission.Base switch
                        {
                            ProjectRight.Browse => rights.CanBrowse,
                            ProjectRight.Work => rights.CanWork,
                            _ => rights.CanAdmin
                        });
                if (has)
                    allowed.Add(permission.Code);
            }
            return rights with { Allowed = allowed };
        }

        public bool MayUnarchive(Grants grants, User user, Project project) => AsIs(grants, user, project).CanAdmin;

        // The rights the rules give, before an archived project takes the work and the changes away.
        private static ProjectRights AsIs(Grants grants, User user, Project project)
        {
            if (user.Isdeleted)
                return ProjectRights.None;
            var admin = project.Leaduserid == user.Id || grants.HasInProject(user, PermissionCodes.ProjectAdmin, project.Id);
            var work = admin || grants.HasInProject(user, PermissionCodes.ProjectWork, project.Id);
            var browse = work || grants.HasInProject(user, PermissionCodes.ProjectBrowse, project.Id);
            return new(browse, work, admin);
        }

        public HashSet<ProjectFeatureKind> FeaturesOf(Guid projectId) =>
            featureRepository.Where(f => f.Projectid == projectId).Select(f => f.Feature).ToHashSet();

        public bool CanCreate(Grants grants, User user) => grants.Has(user, PermissionCodes.ProjectAdmin);

        public Project? Find(string? code)
        {
            var wanted = code?.Trim() ?? string.Empty;
            if (wanted.Length == 0)
                return null;
            if (projectRepository.Where(p => p.Code == wanted).FirstOrDefault() is { } project)
                return project.Isdeleted ? null : project;
            var former = formerCodeRepository.Where(f => f.Code == wanted).Select(f => (Guid?)f.Projectid).FirstOrDefault();
            return former is Guid id ? projectRepository.Where(p => p.Id == id && !p.Isdeleted).FirstOrDefault() : null;
        }

        public (Project Project, ProjectTicket Ticket)? FindTicket(string? key)
        {
            if (!TicketKeys.TryParse(key, out var code, out var number) || Find(code.ToUpperInvariant()) is not { } project)
                return null;
            var projectId = project.Id;
            if (ticketRepository.Where(t => t.Projectid == projectId && t.Number == number && !t.Isdeleted).FirstOrDefault() is { } ticket)
                return (project, ticket);
            // A key it had before it moved: the ticket where it is now.
            var movedId = formerKeyRepository.Where(k => k.Projectid == projectId && k.Number == number).Select(k => (Guid?)k.Projectticketid).FirstOrDefault();
            if (movedId is not Guid id || ticketRepository.Where(t => t.Id == id && !t.Isdeleted).FirstOrDefault() is not { } moved)
                return null;
            var nowId = moved.Projectid;
            var now = projectRepository.Where(p => p.Id == nowId && !p.Isdeleted).FirstOrDefault();
            return now is null ? null : (now, moved);
        }

        public async Task<bool> IsCodeTakenAsync(string code, Guid? projectId) =>
            await projectRepository.AnyAsync(p => p.Code == code && p.Id != projectId)
            || await formerCodeRepository.AnyAsync(f => f.Code == code && f.Projectid != projectId);

        public async Task<List<Project>> AdministeredByAsync(Grants grants, User user) =>
            (await projectRepository.GetAllAsync())
                .Where(p => !p.Isdeleted && RightsOf(grants, user, p).CanAdmin)
                .OrderBy(p => p.Name)
                .ToList();

        public List<User> WorkersOf(Grants grants, Project project, IEnumerable<User> users) =>
            users.Where(u => !u.Isdeleted && RightsOf(grants, u, project).May(TicketPermissions.Assignable))
                .OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                .ToList();

        public ProjectHeaderDto HeaderOf(Project project, ProjectRights rights) => new()
        {
            Id = project.Id,
            Code = project.Code,
            Name = project.Name,
            CanWork = rights.CanWork,
            CanAdmin = rights.CanAdmin,
            Features = ProjectFeatureRules.All.Where(FeaturesOf(project.Id).Contains).Select(f => f.ToString()).ToList(),
            Tone = project.Tone,
            IsArchived = project.Isarchived,
            IsIndependent = ProjectKinds.IsIndependent(project),
            Allowed = TicketPermissions.All.Where(p => rights.May(p.Code)).Select(p => p.Code).ToList()
        };
    }
}
