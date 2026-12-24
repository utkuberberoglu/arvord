using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Organization.Dto;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Organization
{
    // Messages returned from here are shown to the user as they are: plain English, one sentence.
    // Delete is a soft delete (IsDeleted = 1): past workflows keep pointing at the row, and the
    // unique-name indexes (UQ_*_ActiveName) only cover rows not deleted, so a deleted name can be reused.
    // Deleted rows are still returned (the lists show them greyed out) and can be restored.
    // Taking something out of the chart is not deleting; the placement rules live in OrgChart.
    public class OrganizationService(
        IDepartmentRepository departmentRepository,
        IPositionRepository positionRepository,
        IUserRepository userRepository,
        ITemplateWorkflowStepRepository templateStepRepository,
        IPermissionResolver permissionResolver,
        IAdminGuard adminGuard) : IOrganizationService
    {
        public async Task<ServiceResult<OrganizationDto>> GetAsync()
        {
            return ServiceResult<OrganizationDto>.Success(Build(await LoadAsync(), await permissionResolver.LoadAsync()));
        }

        // ---- Departments ------------------------------------------------------------------------

        public async Task<ServiceResult<OrganizationDto>> CreateDepartmentAsync(SaveDepartmentRequest request)
        {
            var chart = await LoadAsync();
            // The first department becomes the root; later ones without a parent wait in the list.
            var department = new Department { Isdeleted = false, Createdat = DateTime.UtcNow, Isroot = !chart.HasRoot };
            return await SaveDepartmentAsync(chart, department, request, isNew: true);
        }

        public async Task<ServiceResult<OrganizationDto>> UpdateDepartmentAsync(Guid id, SaveDepartmentRequest request)
        {
            var chart = await LoadAsync();
            var department = chart.ActiveDepartment(id);
            if (department is null)
                return Fail(Text.Of("organization.departmentNotFound"), HttpStatusCode.NotFound);
            return await SaveDepartmentAsync(chart, department, request, isNew: false);
        }

        // No parent means "not in the chart", except for the root, which never has one.
        private async Task<ServiceResult<OrganizationDto>> SaveDepartmentAsync(OrgChart chart, Department department, SaveDepartmentRequest request, bool isNew)
        {
            var name = request.Name!.Trim();
            if (chart.Departments.Any(d => !d.Isdeleted && SameName(d.Name, name) && d.Id != department.Id))
                return Fail(Text.Of("organization.departmentNameTaken", new { name }));
            if (request.ManagerUserId is Guid managerId && chart.ActiveUser(managerId) is null)
                return Fail(Text.Of("organization.managerNotFound"), HttpStatusCode.NotFound);

            var problem =
                request.ParentDepartmentId is Guid parentId ? chart.PlaceDepartment(department, parentId)
                : department.InChart && !department.Isroot ? chart.RemoveDepartment(department)
                : null;
            if (problem is not null)
                return Fail(problem);

            department.Name = name;
            department.Manageruserid = request.ManagerUserId;
            if (isNew)
            {
                await departmentRepository.AddAsync(department);
                // A new installation's Administrator position waits outside the chart until there is a root: the
                // first root takes it in, as the first start does when the root is already there (FirstAdministrator).
                if (department.Isroot && chart.ActivePosition((await permissionResolver.LoadAsync()).AdminPositionId) is { InChart: false } administrator)
                    administrator.Departmentid = department.Id;
            }
            return await SaveAsync();
        }

        public Task<ServiceResult<OrganizationDto>> RemoveDepartmentFromChartAsync(Guid id) =>
            ChangeAsync(chart => chart.ActiveDepartment(id) is Department department
                ? chart.RemoveDepartment(department)
                : Text.Of("organization.departmentNotFound"));

        public async Task<ServiceResult<OrganizationDto>> DeleteDepartmentAsync(Guid id)
        {
            var chart = await LoadAsync();
            var department = chart.ActiveDepartment(id);
            if (department is null)
                return Fail(Text.Of("organization.departmentNotFound"), HttpStatusCode.NotFound);

            if (department.Isroot)
                return Fail(Text.Of("organization.topDepartmentCannotDelete"));
            if (chart.Positions.Any(p => !p.Isdeleted && p.Departmentid == id))
                return Fail(Text.Of("organization.departmentHasPositions", new { name = department.Name }));
            if (chart.Departments.Any(d => !d.Isdeleted && d.Parentdepartmentid == id))
                return Fail(Text.Of("organization.departmentHasSubDepartments", new { name = department.Name }));
            if (await templateStepRepository.AnyAsync(s => s.Assignment != null && s.Assignment.Assignees.Any(a => a.Departmentid == id) && !s.TemplateWorkflow!.Isdeleted))
                return Fail(Text.Of("organization.assigneeOfStep", new { name = department.Name }));
            if (await templateStepRepository.AnyAsync(s => s.WatchAssignment != null && s.WatchAssignment.Assignees.Any(w => w.Departmentid == id) && !s.TemplateWorkflow!.Isdeleted))
                return Fail(Text.Of("organization.watchesStep", new { name = department.Name }));

            department.Isdeleted = true;
            return await SaveAsync();
        }

        // A restored department comes back to the list, outside the chart.
        public async Task<ServiceResult<OrganizationDto>> RestoreDepartmentAsync(Guid id)
        {
            var chart = await LoadAsync();
            var department = chart.Departments.FirstOrDefault(d => d.Id == id && d.Isdeleted);
            if (department is null)
                return Fail(Text.Of("organization.deletedDepartmentNotFound"), HttpStatusCode.NotFound);
            if (chart.Departments.Any(d => !d.Isdeleted && SameName(d.Name, department.Name)))
                return Fail(Text.Of("organization.departmentNameTakenRestore", new { name = department.Name }));

            department.Isdeleted = false;
            department.Parentdepartmentid = null;
            return await SaveAsync();
        }

        // ---- Positions --------------------------------------------------------------------------

        public async Task<ServiceResult<OrganizationDto>> CreatePositionAsync(SavePositionRequest request)
        {
            var chart = await LoadAsync();
            return await SavePositionAsync(chart, new Position { Isdeleted = false, Createdat = DateTime.UtcNow }, request, isNew: true);
        }

        public async Task<ServiceResult<OrganizationDto>> UpdatePositionAsync(Guid id, SavePositionRequest request)
        {
            var chart = await LoadAsync();
            var position = chart.ActivePosition(id);
            if (position is null)
                return Fail(Text.Of("organization.positionNotFound"), HttpStatusCode.NotFound);
            return await SavePositionAsync(chart, position, request, isNew: false);
        }

        // No department means "not in the chart"; such a position reports to no one.
        private async Task<ServiceResult<OrganizationDto>> SavePositionAsync(OrgChart chart, Position position, SavePositionRequest request, bool isNew)
        {
            var name = request.Name!.Trim();
            if (chart.Positions.Any(p => !p.Isdeleted && SameName(p.Name, name) && p.Id != position.Id))
                return Fail(Text.Of("organization.positionNameTaken", new { name }));

            if (request.DepartmentId is null && position.InChart && await IsAdministratorAsync(position.Id))
                return Fail(AdministratorStays);
            var problem =
                request.DepartmentId is Guid departmentId
                    ? chart.PlacePosition(position, departmentId) ?? chart.AssignManager(position, request.ManagerPositionId)
                : request.ManagerPositionId is not null ? Text.Of("organization.positionNeedsDepartment")
                : position.InChart ? chart.RemovePosition(position)
                : null;
            if (problem is not null)
                return Fail(problem);

            position.Name = name;
            if (isNew)
                await positionRepository.AddAsync(position);
            return await SaveAsync();
        }

        public async Task<ServiceResult<OrganizationDto>> RemovePositionFromChartAsync(Guid id) =>
            await IsAdministratorAsync(id)
                ? Fail(AdministratorStays)
                : await ChangeAsync(chart => chart.ActivePosition(id) is Position position
                    ? chart.RemovePosition(position)
                    : Text.Of("organization.positionNotFound"));

        public async Task<ServiceResult<OrganizationDto>> DeletePositionAsync(Guid id)
        {
            var chart = await LoadAsync();
            var position = chart.ActivePosition(id);
            if (position is null)
                return Fail(Text.Of("organization.positionNotFound"), HttpStatusCode.NotFound);
            if (await IsAdministratorAsync(id))
                return Fail(Text.Of("organization.administratorCannotDelete"));

            if (chart.Users.Any(u => !u.Isdeleted && u.Positionid == id))
                return Fail(Text.Of("organization.positionHasPeople", new { name = position.Name }));
            if (chart.Positions.Any(p => !p.Isdeleted && p.Managerpositionid == id))
                return Fail(Text.Of("organization.positionHasReports", new { name = position.Name }));
            if (await templateStepRepository.AnyAsync(s => s.Assignment != null && s.Assignment.Assignees.Any(a => a.Positionid == id) && !s.TemplateWorkflow!.Isdeleted))
                return Fail(Text.Of("organization.assigneeOfStep", new { name = position.Name }));
            if (await templateStepRepository.AnyAsync(s => s.WatchAssignment != null && s.WatchAssignment.Assignees.Any(w => w.Positionid == id) && !s.TemplateWorkflow!.Isdeleted))
                return Fail(Text.Of("organization.watchesStep", new { name = position.Name }));

            position.Isdeleted = true;
            return await SaveAsync();
        }

        public async Task<ServiceResult<OrganizationDto>> RestorePositionAsync(Guid id)
        {
            var chart = await LoadAsync();
            var position = chart.Positions.FirstOrDefault(p => p.Id == id && p.Isdeleted);
            if (position is null)
                return Fail(Text.Of("organization.deletedPositionNotFound"), HttpStatusCode.NotFound);
            if (chart.Positions.Any(p => !p.Isdeleted && SameName(p.Name, position.Name)))
                return Fail(Text.Of("organization.positionNameTakenRestore", new { name = position.Name }));

            position.Isdeleted = false;
            position.Departmentid = null;
            position.Managerpositionid = null;
            return await SaveAsync();
        }

        // ---- People -----------------------------------------------------------------------------

        // A new person has no password: an administrator gives them a sign-in link (AuthService.PasswordLinkAsync).
        public async Task<ServiceResult<OrganizationDto>> CreateUserAsync(SaveUserRequest request)
        {
            var chart = await LoadAsync();
            var now = DateTime.UtcNow;
            var user = new User { Actor = Actor.Person(now), Isdeleted = false, Createdat = now };
            user.RenewSecurityStamp();
            return await SaveUserAsync(chart, user, request, isNew: true);
        }

        public async Task<ServiceResult<OrganizationDto>> UpdateUserAsync(Guid id, SaveUserRequest request)
        {
            var chart = await LoadAsync();
            var user = chart.ActiveUser(id);
            if (user is null)
                return Fail(Text.Of("common.personNotFound"), HttpStatusCode.NotFound);
            return await SaveUserAsync(chart, user, request, isNew: false);
        }

        private async Task<ServiceResult<OrganizationDto>> SaveUserAsync(OrgChart chart, User user, SaveUserRequest request, bool isNew)
        {
            var email = request.Email!.Trim();
            if (chart.Users.Any(u => u.Id != user.Id && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)))
                return Fail(Text.Of("organization.emailTaken", new { email }));

            if (request.PositionId is Guid positionId)
            {
                var problem = chart.PlaceUser(user, positionId);
                if (problem is not null)
                    return Fail(problem);
            }
            else
            {
                user.Positionid = null;
            }

            user.Firstname = request.FirstName!.Trim();
            user.Lastname = request.LastName!.Trim();
            user.Email = email;
            if (isNew)
                await userRepository.AddAsync(user);
            return await SaveAsync();
        }

        public async Task<ServiceResult<OrganizationDto>> DeleteUserAsync(Guid id)
        {
            var chart = await LoadAsync();
            var user = chart.ActiveUser(id);
            if (user is null)
                return Fail(Text.Of("common.personNotFound"), HttpStatusCode.NotFound);

            var name = FullName(user);
            if (chart.Departments.Any(d => !d.Isdeleted && d.Manageruserid == id))
                return Fail(Text.Of("organization.personManagesDepartment", new { name }));
            if (await templateStepRepository.AnyAsync(s => s.Assignment != null && s.Assignment.Assignees.Any(a => a.Userid == id) && !s.TemplateWorkflow!.Isdeleted))
                return Fail(Text.Of("organization.personAssigneeOfStep", new { name }));
            if (await templateStepRepository.AnyAsync(s => s.WatchAssignment != null && s.WatchAssignment.Assignees.Any(w => w.Userid == id) && !s.TemplateWorkflow!.Isdeleted))
                return Fail(Text.Of("organization.personWatchesStep", new { name }));

            user.Isdeleted = true;
            user.RenewSecurityStamp(); // their sessions end now, and a restore does not bring them back
            return await SaveAsync();
        }

        public async Task<ServiceResult<OrganizationDto>> RestoreUserAsync(Guid id)
        {
            var chart = await LoadAsync();
            var user = chart.Users.FirstOrDefault(u => u.Id == id && u.Isdeleted);
            if (user is null)
                return Fail(Text.Of("organization.deletedPersonNotFound"), HttpStatusCode.NotFound);

            user.Isdeleted = false;
            user.Positionid = null;
            return await SaveAsync();
        }

        // ---- Drag and drop ----------------------------------------------------------------------

        // A user's department is derived from the position, so moving the user is the only change
        // needed. Null takes the person out of the chart.
        public Task<ServiceResult<OrganizationDto>> MoveUserAsync(Guid userId, MoveUserRequest request) =>
            ChangeAsync(chart =>
            {
                var user = chart.ActiveUser(userId);
                if (user is null)
                    return Text.Of("common.personNotFound");
                if (request.PositionId is Guid positionId)
                    return chart.PlaceUser(user, positionId);
                user.Positionid = null;
                return null;
            });

        public Task<ServiceResult<OrganizationDto>> SetPositionManagerAsync(Guid positionId, SetPositionManagerRequest request) =>
            ChangeAsync(chart => chart.ActivePosition(positionId) is Position position
                ? chart.AssignManager(position, request.ManagerPositionId)
                : Text.Of("organization.positionNotFound"));

        // Every user in the position moves with it, because their department comes from the position.
        public Task<ServiceResult<OrganizationDto>> SetPositionDepartmentAsync(Guid positionId, SetPositionDepartmentRequest request) =>
            ChangeAsync(chart => chart.ActivePosition(positionId) is Position position
                ? chart.PlacePosition(position, request.DepartmentId)
                : Text.Of("organization.positionNotFound"));

        // ---- Shared -----------------------------------------------------------------------------

        // The Administrator position (user decision 2026-10-04): whoever sits in it is an administrator. It stays:
        // never deleted, never out of the chart; its last person cannot leave (AdminGuard).
        private static string AdministratorStays => Text.Of("organization.administratorStays");

        private async Task<bool> IsAdministratorAsync(Guid positionId) =>
            (await permissionResolver.LoadAsync()).AdminPositionId == positionId;

        // Loads the organization, applies one change and saves it, or returns the change's message.
        private async Task<ServiceResult<OrganizationDto>> ChangeAsync(Func<OrgChart, string?> change)
        {
            var problem = change(await LoadAsync());
            return problem is null ? await SaveAsync() : Fail(problem);
        }

        // Every change of the organization is saved here, through the administrator guard: deleting or moving a
        // person, a position or a department may take away the last administrator when that comes from above.
        private async Task<ServiceResult<OrganizationDto>> SaveAsync()
        {
            if (await adminGuard.SaveAsync() is string problem)
                return Fail(problem);
            return ServiceResult<OrganizationDto>.Success(Build(await LoadAsync(), await permissionResolver.LoadAsync()));
        }

        // Every row, deleted ones included, tracked so a change can edit them in place.
        private async Task<OrgChart> LoadAsync() => new(
            await departmentRepository.GetAllAsync(),
            await positionRepository.GetAllAsync(),
            await userRepository.GetAllAsync());

        private static OrganizationDto Build(OrgChart chart, Grants grants)
        {
            var activeDepartments = chart.Departments.Where(d => !d.Isdeleted).Select(d => d.Id).ToHashSet();
            var activePositions = chart.Positions.Where(p => !p.Isdeleted).ToDictionary(p => p.Id, p => p.Departmentid);
            var activeUsers = chart.Users.Where(u => !u.Isdeleted).ToList();

            return new OrganizationDto
            {
                Departments = chart.Departments.OrderBy(d => d.Name).Select(d => new OrgDepartmentDto
                {
                    Id = d.Id,
                    Name = d.Name,
                    ParentDepartmentId = Visible(d.Parentdepartmentid, activeDepartments),
                    ManagerUserId = Visible(d.Manageruserid, activeUsers.Select(u => u.Id)),
                    IsRoot = d.Isroot,
                    IsDeleted = d.Isdeleted,
                    InChart = !d.Isdeleted && d.InChart,
                    PositionCount = activePositions.Values.Count(departmentId => departmentId == d.Id),
                    UserCount = activeUsers.Count(u => u.Positionid is Guid pid
                        && activePositions.TryGetValue(pid, out var departmentId)
                        && departmentId == d.Id)
                }).ToList(),

                Positions = chart.Positions.OrderBy(p => p.Name).Select(p => new OrgPositionDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    DepartmentId = Visible(p.Departmentid, activeDepartments),
                    ManagerPositionId = Visible(p.Managerpositionid, activePositions.Keys),
                    IsDeleted = p.Isdeleted,
                    InChart = !p.Isdeleted && p.InChart,
                    IsAdministrator = p.Id == grants.AdminPositionId
                }).ToList(),

                Users = chart.Users.OrderBy(u => u.Firstname).ThenBy(u => u.Lastname).Select(u => new OrgUserDto
                {
                    Id = u.Id,
                    FirstName = u.Firstname,
                    LastName = u.Lastname,
                    Email = u.Email,
                    PositionId = Visible(u.Positionid, activePositions.Keys),
                    IsAdmin = grants.Has(u, PermissionCodes.Admin),
                    IsDeleted = u.Isdeleted,
                    InChart = !u.Isdeleted && u.InChart
                }).ToList()
            };
        }

        // References to deleted rows are returned as null so the screen never points at a missing item.
        private static Guid? Visible(Guid? id, IEnumerable<Guid> visibleIds) =>
            id is Guid value && visibleIds.Contains(value) ? value : null;

        private static string FullName(User user) => $"{user.Firstname} {user.Lastname}";

        // Names are unique whatever their case, as the databases' unique indexes compare them (UQ_*_ActiveName).
        private static bool SameName(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static ServiceResult<OrganizationDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<OrganizationDto>.Fail(message, status);
    }
}
