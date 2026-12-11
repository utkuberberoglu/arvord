using App.Application.Contracts.Persistence;
using App.Application.Texts;
using App.Domain.Entities;
using App.Application.Features.Assignments;
using App.Application.Features.DataLists;
using App.Application.Features.ProcessStart;
using System.Net;

namespace App.Application.Features.Access
{
    /// <summary>
    /// The caller's menu, decided here: the pages they may open (AppPages keys, in menu order) and the processes
    /// they have a page for - the ones they may start (its start step's list); administrators: every process. A
    /// background process is never in it (it is started from the background: schedules, the API).
    /// </summary>
    public record MeDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>The user menu (top right): who is signed in.</summary>
        public string Email { get; set; } = string.Empty;
        public string? PositionName { get; set; }
        public string? DepartmentName { get; set; }
        public bool IsAdmin { get; set; }
        /// <summary>What they say of themselves: Available, Busy or Away (PUT api/Me/Availability).</summary>
        public string Availability { get; set; } = nameof(App.Domain.Enums.Availability.Available);
        /// <summary>The pages the menu shows (AppPages: "search", "organization", …).</summary>
        public List<string> Pages { get; set; } = new();
        public List<MyProcessDto> Processes { get; set; } = new();
        /// <summary>The list pages of the processes' data (SDK 1.14), each in its process's group.</summary>
        public List<DataListMenuDto> Lists { get; set; } = new();
        /// <summary>The menu groups under Processes, in order (all of them; the menu shows the ones with something to open).</summary>
        public List<MenuGroupDto> Groups { get; set; } = new();
        /// <summary>The work tracker's projects the caller may see (the Projects group), by name.</summary>
        public List<MyProjectDto> Projects { get; set; } = new();
        /// <summary>
        /// For an administrator only: a newer Arvord version that arvord.com told of in its answer to the last monthly
        /// installation report (IInstallationReporter.NewerVersion, read from memory); null otherwise.
        /// </summary>
        public string? NewVersion { get; set; }
        /// <summary>The language every screen shows (2026-12-06; Administration → Company settings): "en", "tr".</summary>
        public string Language { get; set; } = App.Domain.Entities.Languages.English;
    }

    /// <summary>A project in the caller's menu; it opens the project's board.</summary>
    public record MyProjectDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>A group under Processes in the menu (TemplateWorkflowGroups).</summary>
    public record MenuGroupDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>A process in the caller's menu, and what they may do with it.</summary>
    public record MyProcessDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool CanStart { get; set; }
        public bool CanDesign { get; set; }
        /// <summary>Its menu group (MeDto.Groups); null: directly under Processes.</summary>
        public Guid? GroupId { get; set; }
        /// <summary>A report: the menu opens it directly (its page), not the process page.</summary>
        public bool IsReport { get; set; }
    }

    /// <summary>Available, Busy or Away.</summary>
    public record SetAvailabilityRequest
    {
        public string? Availability { get; set; }
    }

    public interface IMeService
    {
        Task<ServiceResult<MeDto>> GetAsync();
        /// <summary>The caller's own status (user decision 2026-10-28); kept, and told to everyone online.</summary>
        Task<ServiceResult<MeDto>> SetAvailabilityAsync(SetAvailabilityRequest request);
    }

    public class MeService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        ITemplateWorkflowRepository templateRepository,
        IPermissionResolver permissionResolver,
        IStartAccess startAccess,
        IProcessStartService processStart,
        IDataListService dataLists,
        IGenericRepository<TemplateWorkflowGroup> groupRepository,
        App.Application.Features.Projects.IProjectAccess projectAccess,
        IGenericRepository<Project> projectRepository,
        App.Application.Features.Realtime.IPresence presence,
        App.Application.Features.Installation.IInstallationReporter installation,
        App.Application.Features.Settings.ICompanySettingsService companySettings) : IMeService
    {
        public async Task<ServiceResult<MeDto>> SetAvailabilityAsync(SetAvailabilityRequest request)
        {
            if (currentUser.UserId is not Guid id)
                return ServiceResult<MeDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            if (!Enum.TryParse<App.Domain.Enums.Availability>(request.Availability, out var availability) || !Enum.IsDefined(availability)
                || int.TryParse(request.Availability, out _))
                return ServiceResult<MeDto>.Fail(Text.Of("access.chooseAvailability"));
            App.Domain.Enums.Availability? kept = availability == App.Domain.Enums.Availability.Available ? null : availability;
            await userRepository.SetAvailabilityAsync(id, kept);
            presence.Choose(id, kept);
            return await GetAsync();
        }

        public async Task<ServiceResult<MeDto>> GetAsync()
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            if (user is null || user.Isdeleted)
                return ServiceResult<MeDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            var place = userRepository.Where(u => u.Id == user.Id)
                .Select(u => new { Position = u.Position == null ? null : u.Position.Name, Department = u.Position == null || u.Position.Department == null ? null : u.Position.Department.Name })
                .First();

            var grants = await permissionResolver.LoadAsync();
            var templates = (await templateRepository.GetAllAsync()).Where(t => !t.Isdeleted && !t.Isbackground).OrderBy(t => t.Name).ToList();
            var mayStart = await startAccess.StartableByAsync(templates.Select(t => t.Id), user.Id);
            // A process is listed for whoever may start it; administrators see every process (user decision 2026-10-05).
            var isAdmin = grants.Has(user, PermissionCodes.Admin);
            var processes = new List<MyProcessDto>();
            foreach (var t in templates)
            {
                // Start: may start it, and it can start now (live, its code running).
                var canStart = mayStart.Contains(t.Id) && await processStart.IsStartableAsync(t.Id);
                if (canStart || isAdmin)
                    processes.Add(new MyProcessDto
                    {
                        Id = t.Id,
                        Name = t.Name,
                        CanStart = canStart,
                        CanDesign = grants.Has(user, PermissionCodes.WorkflowDesign, t.Id),
                        GroupId = t.Groupid,
                        IsReport = t.Isreport
                    });
            }
            var codes = grants.CodesOf(user);
            // The Design screen opens for whoever may design at least one process (perhaps by its own rule only).
            if (!codes.Contains(PermissionCodes.WorkflowDesign) && processes.Any(p => p.CanDesign))
                codes.Add(PermissionCodes.WorkflowDesign);
            // The work tracker: the projects they may see (ProjectAccess decides). The Projects page opens for whoever
            // sees at least one, or may create one.
            var projects = (await projectRepository.GetAllAsync())
                .Where(p => !p.Isdeleted && projectAccess.RightsOf(grants, user, p).CanBrowse)
                .OrderBy(p => p.Name)
                .Select(p => new MyProjectDto { Id = p.Id, Code = p.Code, Name = p.Name })
                .ToList();
            if (!codes.Contains(PermissionCodes.ProjectBrowse) && (projects.Count > 0 || projectAccess.CanCreate(grants, user)))
                codes.Add(PermissionCodes.ProjectBrowse);
            // The Permissions page opens for whoever administers at least one project (they see only those projects there).
            if (!codes.Contains(PermissionCodes.ProjectAdmin) && (await projectAccess.AdministeredByAsync(grants, user)).Count > 0)
                codes.Add(PermissionCodes.ProjectAdmin);
            return ServiceResult<MeDto>.Success(new MeDto
            {
                Projects = projects,
                UserId = user.Id,
                Name = $"{user.Firstname} {user.Lastname}",
                Email = user.Email,
                PositionName = place.Position,
                DepartmentName = place.Department,
                IsAdmin = isAdmin,
                NewVersion = isAdmin ? installation.NewerVersion : null,
                Availability = (user.Availability ?? App.Domain.Enums.Availability.Available).ToString(),
                Pages = AppPages.OpenFor(codes),
                Processes = processes,
                Lists = await dataLists.MenuAsync(user, isAdmin, mayStart),
                Groups = (await groupRepository.GetAllAsync()).OrderBy(g => g.Sortorder).ThenBy(g => g.Name)
                    .Select(g => new MenuGroupDto { Id = g.Id, Name = g.Name }).ToList(),
                Language = await companySettings.LanguageAsync()
            });
        }
    }
}
