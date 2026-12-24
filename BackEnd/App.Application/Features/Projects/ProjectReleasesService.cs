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
    /// <summary>A version on the Releases screen: its state (its own), how many tickets are to ship in it and how many of them are done (derived).</summary>
    public record ReleaseVersionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>yyyy-MM-dd, or null.</summary>
        public string? StartDate { get; set; }
        public string? ReleaseDate { get; set; }
        public bool IsReleased { get; set; }
        public bool IsArchived { get; set; }
        /// <summary>Not released and its release day has passed.</summary>
        public bool IsLate { get; set; }
        /// <summary>The tickets that ship in it (its fix version), and how many of them are done.</summary>
        public int Tickets { get; set; }
        public int Done { get; set; }
    }

    public record ReleaseComponentDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid? LeadUserId { get; set; }
        public string? LeadName { get; set; }
        public int Tickets { get; set; }
    }

    /// <summary>A project's Releases screen: its versions (in order) and its components.</summary>
    public record ProjectReleasesDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public List<ReleaseVersionDto> Versions { get; set; } = new();
        public List<ReleaseComponentDto> Components { get; set; } = new();
        /// <summary>Who may lead a component (for someone who may change them).</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>Whether the caller may change them (they administer the project).</summary>
        public bool CanChange { get; set; }
    }

    /// <summary>A version as it is saved: an Id for one there is (none: a new one); days as yyyy-MM-dd.</summary>
    public record VersionRequest(Guid? Id, string? Name, string? Description, string? StartDate, string? ReleaseDate, bool Archived);
    /// <summary>The project's versions as a whole list, in their order: one left out is removed (and taken off its tickets).</summary>
    public record SaveVersionsRequest(List<VersionRequest>? Versions);
    /// <summary>Released or not; on release, the day (empty: today) and where its unfinished tickets go (null: they stay in it).</summary>
    public record ReleaseRequest(bool Released, string? ReleaseDate, Guid? MoveOpenTo);
    public record ComponentRequest(Guid? Id, string? Name, string? Description, Guid? LeadUserId);
    /// <summary>The project's components as a whole list: one left out is removed (and taken off its tickets).</summary>
    public record SaveComponentsRequest(List<ComponentRequest>? Components);

    /// <summary>
    /// A project's versions and components (2026-11-06, the work tracking plan's P3): everyone who may see the project sees them;
    /// whoever administers it changes them. A version's state is its own (released, archived), the rest is derived from its
    /// tickets. Releasing a version may move its unfinished tickets to another version (their fix version).
    /// </summary>
    public interface IProjectReleasesService
    {
        Task<ServiceResult<ProjectReleasesDto>> GetAsync(string? code);
        Task<ServiceResult<ProjectReleasesDto>> SaveVersionsAsync(string? code, SaveVersionsRequest request);
        Task<ServiceResult<ProjectReleasesDto>> ReleaseAsync(string? code, Guid versionId, ReleaseRequest request);
        Task<ServiceResult<ProjectReleasesDto>> SaveComponentsAsync(string? code, SaveComponentsRequest request);
    }

    public sealed class ProjectReleasesService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IUserRepository userRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<ProjectVersion> versionRepository,
        IGenericRepository<ProjectTicketVersion> ticketVersionRepository,
        IGenericRepository<ProjectComponent> componentRepository,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        ITicketNews news,
        IUnitOfWork unitOfWork) : IProjectReleasesService
    {
        public async Task<ServiceResult<ProjectReleasesDto>> GetAsync(string? code)
        {
            var (project, rights, problem) = await OpenAsync(code, change: false);
            return problem ?? ServiceResult<ProjectReleasesDto>.Success(await BuildAsync(project!, rights));
        }

        public async Task<ServiceResult<ProjectReleasesDto>> SaveVersionsAsync(string? code, SaveVersionsRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code, change: true);
            if (problem is not null)
                return problem;
            var projectId = project!.Id;
            var rows = (await versionRepository.GetAllAsync()).Where(v => v.Projectid == projectId && !v.Isdeleted).ToList();
            var asked = request.Versions ?? [];
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var checkedItems = new List<(ProjectVersion? Row, VersionRequest Asked, string Name, DateTime? Start, DateTime? Release)>();
            foreach (var item in asked)
            {
                var name = item.Name?.Trim() ?? string.Empty;
                if (name.Length is 0 or > 100)
                    return Fail(Text.Of("projects.versionName"));
                if (!names.Add(name))
                    return Fail(Text.Of("projects.versionNameTwice", new { name }));
                if (!TryDay(item.StartDate, out var start) || !TryDay(item.ReleaseDate, out var release))
                    return Fail(Text.Of("projects.versionDays"));
                if (start is not null && release is not null && release < start)
                    return Fail(Text.Of("projects.versionReleasedBeforeStart", new { name }));
                if (item.Description is { Length: > 2000 })
                    return Fail(Text.Of("projects.versionDescriptionTooLong"));
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("projects.versionGone"), HttpStatusCode.Conflict);
                checkedItems.Add((row, item, name, start, release));
            }
            // One left out is removed: its tickets lose it (a removed version is no longer anyone's).
            foreach (var gone in rows.Where(r => checkedItems.All(c => c.Row?.Id != r.Id)))
            {
                gone.Isdeleted = true;
                var goneId = gone.Id;
                foreach (var link in ticketVersionRepository.Where(v => v.Projectversionid == goneId).ToList())
                    ticketVersionRepository.Delete(link);
            }
            for (var i = 0; i < checkedItems.Count; i++)
            {
                var (row, item, name, start, release) = checkedItems[i];
                if (row is null)
                {
                    row = new ProjectVersion { Id = Guid.NewGuid(), Projectid = projectId, Createdat = DateTime.UtcNow };
                    await versionRepository.AddAsync(row);
                }
                row.Name = name;
                row.Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();
                row.Startdate = start;
                row.Releasedate = release;
                row.Isarchived = item.Archived;
                row.Sortorder = i + 1;
            }
            return await SaveAsync(project, rights);
        }

        public async Task<ServiceResult<ProjectReleasesDto>> ReleaseAsync(string? code, Guid versionId, ReleaseRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code, change: true);
            if (problem is not null)
                return problem;
            var projectId = project!.Id;
            var version = (await versionRepository.GetAllAsync()).FirstOrDefault(v => v.Id == versionId && v.Projectid == projectId && !v.Isdeleted);
            if (version is null)
                return Fail(Text.Of("projects.versionNotFound"), HttpStatusCode.NotFound);
            if (!request.Released)
            {
                version.Isreleased = false;
                return await SaveAsync(project, rights);
            }
            if (version.Isarchived)
                return Fail(Text.Of("projects.archivedVersionNotReleased"));
            if (version.Isreleased)
                return Fail(Text.Of("projects.versionReleasedAlready"));
            if (!TryDay(request.ReleaseDate, out var day))
                return Fail(Text.Of("projects.releaseDay"));
            version.Isreleased = true;
            version.Releasedate = day ?? version.Releasedate ?? DateTime.UtcNow.Date;
            if (version.Startdate is not null && version.Releasedate < version.Startdate)
                return Fail(Text.Of("projects.releaseAfterStart"));
            // Its unfinished tickets move on to the version chosen (their fix version), or stay.
            if (request.MoveOpenTo is Guid targetId)
            {
                var target = versionRepository.Where(v => v.Id == targetId && v.Projectid == projectId && !v.Isdeleted && !v.Isreleased && !v.Isarchived).FirstOrDefault();
                if (target is null || targetId == versionId)
                    return Fail(Text.Of("projects.moveUnfinished"));
                var done = statusRepository.Where(s => s.Category == TicketStatusCategory.Done).Select(s => s.Id).ToList();
                var open = ticketRepository.Where(t => t.Projectid == projectId && !t.Isdeleted && !done.Contains(t.Ticketstatusid)).Select(t => t.Id).ToList();
                var moving = ticketVersionRepository.Where(v => v.Projectversionid == versionId && v.Kind == TicketVersionKinds.Fix && open.Contains(v.Projectticketid)).ToList();
                var there = ticketVersionRepository.Where(v => v.Projectversionid == targetId && v.Kind == TicketVersionKinds.Fix).Select(v => v.Projectticketid).ToHashSet();
                foreach (var link in moving)
                {
                    ticketVersionRepository.Delete(link);
                    if (!there.Contains(link.Projectticketid))
                        await ticketVersionRepository.AddAsync(new ProjectTicketVersion
                        {
                            Projectticketid = link.Projectticketid, Projectversionid = targetId, Kind = TicketVersionKinds.Fix, Createdat = DateTime.UtcNow
                        });
                }
            }
            return await SaveAsync(project, rights);
        }

        public async Task<ServiceResult<ProjectReleasesDto>> SaveComponentsAsync(string? code, SaveComponentsRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code, change: true);
            if (problem is not null)
                return problem;
            var projectId = project!.Id;
            var rows = (await componentRepository.GetAllAsync()).Where(c => c.Projectid == projectId && !c.Isdeleted).ToList();
            var asked = request.Components ?? [];
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var people = (await userRepository.GetAllAsync()).Where(u => !u.Isdeleted).Select(u => u.Id).ToHashSet();
            var checkedItems = new List<(ProjectComponent? Row, ComponentRequest Asked, string Name)>();
            foreach (var item in asked)
            {
                var name = item.Name?.Trim() ?? string.Empty;
                if (name.Length is 0 or > 100)
                    return Fail(Text.Of("projects.componentName"));
                if (!names.Add(name))
                    return Fail(Text.Of("projects.componentNameTwice", new { name }));
                if (item.Description is { Length: > 1000 })
                    return Fail(Text.Of("projects.componentDescriptionTooLong"));
                if (item.LeadUserId is Guid lead && !people.Contains(lead))
                    return Fail(Text.Of("projects.componentLeadNotFound"));
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("projects.componentGone"), HttpStatusCode.Conflict);
                checkedItems.Add((row, item, name));
            }
            foreach (var gone in rows.Where(r => checkedItems.All(c => c.Row?.Id != r.Id)))
            {
                gone.Isdeleted = true;
                var goneId = gone.Id;
                foreach (var link in ticketComponentRepository.Where(c => c.Projectcomponentid == goneId).ToList())
                    ticketComponentRepository.Delete(link);
            }
            foreach (var (row, item, name) in checkedItems)
            {
                var component = row;
                if (component is null)
                {
                    component = new ProjectComponent { Id = Guid.NewGuid(), Projectid = projectId, Createdat = DateTime.UtcNow };
                    await componentRepository.AddAsync(component);
                }
                component.Name = name;
                component.Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();
                component.Leaduserid = item.LeadUserId;
            }
            return await SaveAsync(project, rights);
        }

        // ---- Helpers --------------------------------------------------------------------------

        private static bool TryDay(string? text, out DateTime? day)
        {
            day = null;
            if (string.IsNullOrWhiteSpace(text))
                return true;
            if (!DateTime.TryParseExact(text.Trim(), TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return false;
            day = parsed;
            return true;
        }

        private async Task<ServiceResult<ProjectReleasesDto>> SaveAsync(Project project, ProjectRights rights)
        {
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(project.Id);
            return ServiceResult<ProjectReleasesDto>.Success(await BuildAsync(project, rights));
        }

        // Everyone who may see the project opens it; change: only someone who administers it (an archived project changes no more).
        private async Task<(Project? Project, ProjectRights Rights, ServiceResult<ProjectReleasesDto>? Problem)> OpenAsync(string? code, bool change)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, ProjectRights.None, Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            if (projectAccess.Find(code) is not { } project)
                return (null, ProjectRights.None, Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            if (!rights.CanBrowse)
                return (project, rights, Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden));
            if (change && !rights.CanAdmin)
                return (project, rights, Fail(project.Isarchived ? Text.Of("projects.archivedBringBack")
                    : Text.Of("projects.releasesNotYours"), HttpStatusCode.Forbidden));
            return (project, rights, null);
        }

        private async Task<ProjectReleasesDto> BuildAsync(Project project, ProjectRights rights)
        {
            var projectId = project.Id;
            var done = statusRepository.Where(s => s.Category == TicketStatusCategory.Done).Select(s => s.Id).ToHashSet();
            var tickets = ticketRepository.Where(t => t.Projectid == projectId && !t.Isdeleted).Select(t => new { t.Id, t.Ticketstatusid }).ToList()
                .ToDictionary(t => t.Id, t => done.Contains(t.Ticketstatusid));
            var versions = versionRepository.Where(v => v.Projectid == projectId && !v.Isdeleted).OrderBy(v => v.Sortorder).ThenBy(v => v.Name).ToList();
            var versionIds = versions.Select(v => v.Id).ToList();
            var fixes = ticketVersionRepository.Where(v => versionIds.Contains(v.Projectversionid) && v.Kind == TicketVersionKinds.Fix)
                .Select(v => new { v.Projectversionid, v.Projectticketid }).ToList()
                .Where(v => tickets.ContainsKey(v.Projectticketid)).ToLookup(v => v.Projectversionid, v => tickets[v.Projectticketid]);
            var components = componentRepository.Where(c => c.Projectid == projectId && !c.Isdeleted).OrderBy(c => c.Name).ToList();
            var componentIds = components.Select(c => c.Id).ToList();
            var perComponent = ticketComponentRepository.Where(c => componentIds.Contains(c.Projectcomponentid)).Select(c => new { c.Projectcomponentid, c.Projectticketid }).ToList()
                .Where(c => tickets.ContainsKey(c.Projectticketid)).GroupBy(c => c.Projectcomponentid).ToDictionary(g => g.Key, g => g.Count());
            var users = (await userRepository.GetAllAsync()).ToDictionary(u => u.Id);
            var grants = rights.CanAdmin ? await permissionResolver.LoadAsync() : null;
            var today = DateTime.UtcNow.Date;
            string? Day(DateTime? d) => d?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture);
            return new ProjectReleasesDto
            {
                Project = projectAccess.HeaderOf(project, rights),
                CanChange = rights.CanAdmin,
                Versions = versions.Select(v => new ReleaseVersionDto
                {
                    Id = v.Id, Name = v.Name, Description = v.Description, StartDate = Day(v.Startdate), ReleaseDate = Day(v.Releasedate),
                    IsReleased = v.Isreleased, IsArchived = v.Isarchived, IsLate = !v.Isreleased && !v.Isarchived && v.Releasedate is DateTime r && r < today,
                    Tickets = fixes[v.Id].Count(), Done = fixes[v.Id].Count(d => d)
                }).ToList(),
                Components = components.Select(c => new ReleaseComponentDto
                {
                    Id = c.Id, Name = c.Name, Description = c.Description, LeadUserId = c.Leaduserid,
                    LeadName = c.Leaduserid is Guid lead && users.TryGetValue(lead, out var person) ? PersonName.Of(person) : null,
                    Tickets = perComponent.GetValueOrDefault(c.Id)
                }).ToList(),
                // A component's lead: someone who may see the project.
                People = grants is not null
                    ? users.Values.Where(u => !u.Isdeleted && projectAccess.RightsOf(grants, u, project).CanBrowse)
                        .Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) }).OrderBy(p => p.Name).ToList()
                    : []
            };
        }

        private static ServiceResult<ProjectReleasesDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<ProjectReleasesDto>.Fail(message, status);
    }
}
