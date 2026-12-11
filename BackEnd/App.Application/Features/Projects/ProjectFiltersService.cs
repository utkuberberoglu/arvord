using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Projects
{
    /// <summary>A saved filter as a list shows it: Mine / shared by someone else / the board's quick filter; CanChange: the caller may rename, change or remove it.</summary>
    public record TicketFilterDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public TicketListQuery Query { get; set; } = new(null, null, null, null, null, null, null, null, null, null);
        public bool IsMine { get; set; }
        public bool IsShared { get; set; }
        public bool IsBoard { get; set; }
        public bool CanChange { get; set; }
        /// <summary>Who saved it (a shared one of someone else); null for the caller's own and the board's.</summary>
        public string? OwnerName { get; set; }
    }

    public record TicketFiltersDto
    {
        public List<TicketFilterDto> Filters { get; set; } = new();
    }

    /// <summary>A filter to save: its name, what it lets through, shared with everyone who may see the project, or the board's quick filter.</summary>
    public record SaveTicketFilterRequest(string? Name, TicketListQuery? Query, bool Shared = false, bool ForBoard = false);

    /// <summary>
    /// A project's saved filters (2026-11-06): a person saves the Tickets list's filter under a name, for themselves or shared
    /// with everyone who may see the project; whoever administers the project saves the board's quick filters (10 at most).
    /// A person's filter is changed only by them, the board's by who administers the project. What a filter lets through is
    /// TicketFilter's.
    /// </summary>
    public interface IProjectFiltersService
    {
        /// <summary>The filters the caller sees in the project: their own, the shared ones, the board's.</summary>
        List<TicketFilterDto> ListOf(Project project, User user, ProjectRights rights);
        Task<ServiceResult<TicketFiltersDto>> SaveAsync(string? code, SaveTicketFilterRequest request);
        Task<ServiceResult<TicketFiltersDto>> ChangeAsync(string? code, Guid filterId, SaveTicketFilterRequest request);
        Task<ServiceResult<TicketFiltersDto>> DeleteAsync(string? code, Guid filterId);
    }

    public sealed class ProjectFiltersService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IUserRepository userRepository,
        IGenericRepository<ProjectFilter> filterRepository,
        IUnitOfWork unitOfWork) : IProjectFiltersService
    {
        public const int MostOnBoard = 10;

        public List<TicketFilterDto> ListOf(Project project, User user, ProjectRights rights)
        {
            var projectId = project.Id;
            var userId = user.Id;
            var rows = filterRepository.Where(f => f.Projectid == projectId && (f.Userid == userId || f.Userid == null || f.Isshared)).ToList();
            var ownerIds = rows.Where(r => r.Userid is Guid id && id != userId).Select(r => r.Userid!.Value).Distinct().ToList();
            var owners = ownerIds.Count == 0 ? new Dictionary<Guid, string>()
                : userRepository.Where(u => ownerIds.Contains(u.Id)).ToList().ToDictionary(u => u.Id, PersonName.Of);
            return rows
                .OrderBy(r => r.Userid == userId ? 0 : r.Userid is null ? 2 : 1).ThenBy(r => r.Name)
                .Select(r => new TicketFilterDto
                {
                    Id = r.Id,
                    Name = r.Name,
                    Query = TicketFilter.Read(r.Query),
                    IsMine = r.Userid == userId,
                    IsShared = r.Isshared,
                    IsBoard = r.Userid is null,
                    CanChange = r.Userid == userId || (r.Userid is null && rights.CanAdmin),
                    OwnerName = r.Userid is Guid owner && owner != userId ? owners.GetValueOrDefault(owner, Text.Of("notifications.someone")) : null
                }).ToList();
        }

        public async Task<ServiceResult<TicketFiltersDto>> SaveAsync(string? code, SaveTicketFilterRequest request)
        {
            var (project, user, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return problem;
            if (request.ForBoard && !rights.CanAdmin)
                return Fail(Text.Of("projects.boardFiltersNotYours"), HttpStatusCode.Forbidden);
            var projectId = project!.Id;
            if (request.ForBoard && filterRepository.Where(f => f.Projectid == projectId && f.Userid == null).Count() >= MostOnBoard)
                return Fail(Text.Of("projects.boardFiltersMost", new { max = MostOnBoard }));
            var owner = request.ForBoard ? (Guid?)null : user!.Id;
            var row = new ProjectFilter { Id = Guid.NewGuid(), Projectid = projectId, Userid = owner, Createdat = DateTime.UtcNow };
            if (Fill(row, request, project, owner, null) is { } refused)
                return refused;
            await filterRepository.AddAsync(row);
            await unitOfWork.SaveChangesAsync();
            return Answer(project, user!, rights);
        }

        public async Task<ServiceResult<TicketFiltersDto>> ChangeAsync(string? code, Guid filterId, SaveTicketFilterRequest request)
        {
            var (project, user, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return problem;
            var (row, refused) = await MineAsync(project!, user!, rights, filterId);
            if (refused is not null)
                return refused;
            if (Fill(row!, request, project!, row!.Userid, row.Id) is { } wrong)
                return wrong;
            filterRepository.Update(row);
            await unitOfWork.SaveChangesAsync();
            return Answer(project!, user!, rights);
        }

        public async Task<ServiceResult<TicketFiltersDto>> DeleteAsync(string? code, Guid filterId)
        {
            var (project, user, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return problem;
            var (row, refused) = await MineAsync(project!, user!, rights, filterId);
            if (refused is not null)
                return refused;
            filterRepository.Delete(row!);
            await unitOfWork.SaveChangesAsync();
            return Answer(project!, user!, rights);
        }

        // ---- Helpers --------------------------------------------------------------------------

        // Its name (unique for its owner in the project) and its filter; a person's may be shared, the board's always is.
        private ServiceResult<TicketFiltersDto>? Fill(ProjectFilter row, SaveTicketFilterRequest request, Project project, Guid? owner, Guid? self)
        {
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length is 0 or > 100)
                return Fail(Text.Of("projects.filterName"));
            var projectId = project.Id;
            if (filterRepository.Where(f => f.Projectid == projectId && f.Userid == owner && f.Name == name && f.Id != self).Any())
                return Fail(Text.Of("projects.filterNameTaken", new { name }));
            row.Name = name;
            row.Query = TicketFilter.Store(request.Query ?? new TicketListQuery(null, null, null, null, null, null, null, null, null, null));
            row.Isshared = owner is not null && request.Shared;
            return null;
        }

        // A filter of the project the caller may change: their own, or the board's for who administers the project.
        private async Task<(ProjectFilter? Row, ServiceResult<TicketFiltersDto>? Refused)> MineAsync(Project project, User user, ProjectRights rights, Guid filterId)
        {
            var row = await filterRepository.GetByIdAsync(filterId);
            if (row is null || row.Projectid != project.Id || (row.Userid is Guid owner && owner != user.Id && !row.Isshared))
                return (null, Fail(Text.Of("projects.filterNotFound"), HttpStatusCode.NotFound));
            if (row.Userid is null ? !rights.CanAdmin : row.Userid != user.Id)
                return (null, Fail(row.Userid is null ? Text.Of("projects.boardFilterChangedByAdmin") : Text.Of("projects.filterChangedBySaver"), HttpStatusCode.Forbidden));
            return (row, null);
        }

        // Everyone who may see the project keeps filters (a view: an archived project too).
        private async Task<(Project? Project, User? User, ProjectRights Rights, ServiceResult<TicketFiltersDto>? Problem)> OpenAsync(string? code)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, null, ProjectRights.None, Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            if (projectAccess.Find(code) is not { } project)
                return (null, user, ProjectRights.None, Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            return rights.CanBrowse
                ? (project, user, rights, null)
                : (project, user, rights, Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden));
        }

        private ServiceResult<TicketFiltersDto> Answer(Project project, User user, ProjectRights rights) =>
            ServiceResult<TicketFiltersDto>.Success(new TicketFiltersDto { Filters = ListOf(project, user, rights) });

        private static ServiceResult<TicketFiltersDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<TicketFiltersDto>.Fail(message, status);
    }
}
