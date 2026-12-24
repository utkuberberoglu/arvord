using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Projects
{
    /// <summary>One target of a detailed permission's rule: a person, a position, a department (and its sub-departments), everyone; Excluded: denied.</summary>
    public record RuleTargetDto
    {
        public string Type { get; set; } = string.Empty;
        public Guid? Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool Excluded { get; set; }
    }

    /// <summary>
    /// A detailed permission as a project (or the company default) has it: Source says where it comes from - "Base" (no rule
    /// written: it follows Work / Admin / Browse), "General" (the company's rule), "Project" (the project's own) - and Targets
    /// who the deciding rule names.
    /// </summary>
    public record DetailedPermissionDto
    {
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        /// <summary>Browse, Work or Admin: what it follows while no rule is written.</summary>
        public string Base { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public List<RuleTargetDto> Targets { get; set; } = new();
    }

    public record DetailedPermissionsDto
    {
        /// <summary>The project (null: the company's defaults).</summary>
        public ProjectHeaderDto? Project { get; set; }
        public List<DetailedPermissionDto> Permissions { get; set; } = new();
        /// <summary>Whether the caller may change them (a project: who administers it; the defaults: an administrator).</summary>
        public bool CanChange { get; set; }
        /// <summary>Who a rule may name (the picker's choices).</summary>
        public List<App.Application.Features.InstanceFlow.Dto.FlowAssigneeDto> Choices { get; set; } = new();
    }

    /// <summary>A rule for one detailed permission: who has it (Excluded: denied); UseDefault: no rule of its own any more.</summary>
    public record SetDetailedPermissionRequest(List<AssigneeRequest>? Targets, bool UseDefault = false);

    /// <summary>
    /// The project's detailed permissions (2026-11-06, the work tracking plan's P1c): who may delete tickets, edit anyone's comments,
    /// manage sprints... Each is a Permissions rule (TicketPermissions): a project's own (written by who administers it), else
    /// the company default (written by an administrator), else its base right. The evaluator is ProjectAccess.RightsOf.
    /// </summary>
    public interface IProjectPermissionsService
    {
        Task<ServiceResult<DetailedPermissionsDto>> GetAsync(string? code);
        Task<ServiceResult<DetailedPermissionsDto>> SetAsync(string? code, string? permission, SetDetailedPermissionRequest request);
        Task<ServiceResult<DetailedPermissionsDto>> GetDefaultsAsync();
        Task<ServiceResult<DetailedPermissionsDto>> SetDefaultAsync(string? permission, SetDetailedPermissionRequest request);
    }

    public sealed class ProjectPermissionsService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IPermissionRepository permissionRepository,
        IAssignmentRepository assignmentRepository,
        IAssignmentLists assignmentLists,
        IAssigneeResolver assigneeResolver,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IUnitOfWork unitOfWork) : IProjectPermissionsService
    {
        private static readonly string[] Targets = ["Everyone", .. AssigneeTypes.People];

        public async Task<ServiceResult<DetailedPermissionsDto>> GetAsync(string? code)
        {
            var (project, rights, problem) = await OpenAsync(code);
            return problem ?? ServiceResult<DetailedPermissionsDto>.Success(await BuildAsync(project, rights.CanAdmin, rights));
        }

        public async Task<ServiceResult<DetailedPermissionsDto>> SetAsync(string? code, string? permission, SetDetailedPermissionRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return problem;
            if (!rights.CanAdmin)
                return Fail(Text.Of("projects.permissionsNotYours"), HttpStatusCode.Forbidden);
            return await WriteAsync(project, permission, request, () => BuildAsync(project, true, null));
        }

        public async Task<ServiceResult<DetailedPermissionsDto>> GetDefaultsAsync()
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var admin = (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin);
            return ServiceResult<DetailedPermissionsDto>.Success(await BuildAsync(null, admin, null));
        }

        public async Task<ServiceResult<DetailedPermissionsDto>> SetDefaultAsync(string? permission, SetDetailedPermissionRequest request)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            if (!(await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin))
                return Fail(Text.Of("projects.defaultPermissionsAdminOnly"), HttpStatusCode.Forbidden);
            return await WriteAsync(null, permission, request, () => BuildAsync(null, true, null));
        }

        // Writes the rule of one permission (the project's own, or the company default): its list, or none (UseDefault).
        private async Task<ServiceResult<DetailedPermissionsDto>> WriteAsync(Project? project, string? permission, SetDetailedPermissionRequest request,
            Func<Task<DetailedPermissionsDto>> answer)
        {
            if (TicketPermissions.Of(permission) is not { } info)
                return Fail(Text.Of("projects.permissionNotFound"), HttpStatusCode.NotFound);
            var projectId = project?.Id;
            var rules = await permissionRepository.GetRulesAsync();
            var rule = rules.FirstOrDefault(r => r.Code == info.Code && r.Projectid == projectId && r.Templateworkflowid == null);
            if (request.UseDefault)
            {
                if (rule is not null)
                {
                    if (await assignmentRepository.GetListAsync(rule.Assignmentid) is { } gone)
                        assignmentRepository.Delete(gone);
                    permissionRepository.Delete(rule);
                    await unitOfWork.SaveChangesAsync();
                }
                return ServiceResult<DetailedPermissionsDto>.Success(await answer());
            }
            var current = rule is null ? null : await assignmentRepository.GetListAsync(rule.Assignmentid);
            var (list, problem) = await assignmentLists.ReplaceAsync(current, request.Targets ?? [], Targets,
                Text.Of("projects.permissionTargets"));
            if (problem is not null)
                return Fail(problem);
            if (rule is null)
            {
                if (list is not null && current is null)
                    await assignmentRepository.AddAsync(list);
                await permissionRepository.AddAsync(new Permission
                {
                    Id = Guid.NewGuid(), Code = info.Code, Projectid = projectId, Assignmentid = list?.Id, Createdat = DateTime.UtcNow
                });
            }
            else
            {
                if (list is not null && current is null)
                    await assignmentRepository.AddAsync(list);
                rule.Assignmentid = list?.Id; // an empty list: nobody but the lead and the administrators
            }
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<DetailedPermissionsDto>.Success(await answer());
        }

        private async Task<(Project Project, ProjectRights Rights, ServiceResult<DetailedPermissionsDto>? Problem)> OpenAsync(string? code)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null!, ProjectRights.None, Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            if (projectAccess.Find(code) is not { } project)
                return (null!, ProjectRights.None, Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            return rights.CanBrowse
                ? (project, rights, null)
                : (project, rights, Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden));
        }

        private async Task<DetailedPermissionsDto> BuildAsync(Project? project, bool canChange, ProjectRights? rights)
        {
            var rules = await permissionRepository.GetRulesAsync();
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            var user = await projectAccess.CallerAsync();
            var dto = new DetailedPermissionsDto
            {
                Project = project is null ? null
                    : projectAccess.HeaderOf(project, rights ?? projectAccess.RightsOf(await permissionResolver.LoadAsync(), user!, project)),
                CanChange = canChange,
                Choices = canChange
                    ? assignees.Choices(await userRepository.GetAllAsync(), await positionRepository.GetAllAsync(), await departmentRepository.GetAllAsync(), Targets)
                    : []
            };
            foreach (var info in TicketPermissions.All)
            {
                var own = project is null ? null : rules.FirstOrDefault(r => r.Code == info.Code && r.Projectid == project.Id);
                var general = rules.FirstOrDefault(r => r.Code == info.Code && Grants.IsGeneral(r));
                var deciding = own ?? general;
                dto.Permissions.Add(new DetailedPermissionDto
                {
                    Code = info.Code,
                    Label = info.Label,
                    Group = info.Group,
                    Description = info.Description,
                    Base = info.Base.ToString(),
                    Source = own is not null ? "Project" : general is not null ? "General" : "Base",
                    Targets = (deciding?.Assignees ?? []).OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(a => new RuleTargetDto
                    {
                        Type = a.Assigneetype,
                        Id = a.Userid ?? a.Positionid ?? a.Departmentid,
                        Name = assignees.LabelOf(a.Assigneetype, a.Userid, a.Positionid, a.Departmentid),
                        Excluded = a.Isexcluded
                    }).ToList()
                });
            }
            return dto;
        }

        private static ServiceResult<DetailedPermissionsDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<DetailedPermissionsDto>.Fail(message, status);
    }
}
