using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.ProcessGroups
{
    /// <summary>A group of processes in the menu, with how many processes are in it (a group with any cannot be removed).</summary>
    public record ProcessGroupDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ProcessCount { get; set; }
    }

    /// <summary>
    /// The menu groups in their order, and - when asked for one process - the group it is in. CanManage: the caller is an
    /// administrator (only they make groups and put processes in them).
    /// </summary>
    public record ProcessGroupsDto
    {
        public List<ProcessGroupDto> Groups { get; set; } = new();
        public Guid? ProcessGroupId { get; set; }
        public bool CanManage { get; set; }
    }

    public record SaveProcessGroupRequest(string Name);
    public record OrderProcessGroupsRequest(List<Guid> Ids);
    public record SetProcessGroupRequest(Guid? GroupId);

    public interface IProcessGroupsService
    {
        Task<ServiceResult<ProcessGroupsDto>> GetAsync(Guid? templateId);
        Task<ServiceResult<ProcessGroupsDto>> CreateAsync(SaveProcessGroupRequest request);
        Task<ServiceResult<ProcessGroupsDto>> RenameAsync(Guid id, SaveProcessGroupRequest request);
        Task<ServiceResult<ProcessGroupsDto>> OrderAsync(OrderProcessGroupsRequest request);
        Task<ServiceResult<ProcessGroupsDto>> DeleteAsync(Guid id);
        Task<ServiceResult<ProcessGroupsDto>> SetProcessGroupAsync(Guid templateId, SetProcessGroupRequest request);
    }

    /// <summary>
    /// The menu groups of processes (user decision 2026-10-08): one level under Processes; a process and its list pages
    /// sit in its group. The one place for their rules: names are unique, a group with processes is not removed, only
    /// an administrator changes them; whoever may design processes sees them (Design list, process settings).
    /// </summary>
    public sealed class ProcessGroupsService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        IGenericRepository<TemplateWorkflowGroup> groupRepository,
        ITemplateWorkflowRepository templateRepository,
        IUnitOfWork unitOfWork) : IProcessGroupsService
    {
        private const int NameLength = 100; // the column's size (TemplateWorkflowGroups.Name)

        public async Task<ServiceResult<ProcessGroupsDto>> GetAsync(Guid? templateId)
        {
            var (canSee, canManage) = await RightsAsync();
            if (!canSee)
                return Forbidden();
            return ServiceResult<ProcessGroupsDto>.Success(await ListAsync(templateId, canManage));
        }

        public async Task<ServiceResult<ProcessGroupsDto>> CreateAsync(SaveProcessGroupRequest request)
        {
            if (await ManageProblemAsync() is { } denied)
                return denied;
            var groups = await groupRepository.GetAllAsync();
            if (NameProblem(request.Name, groups, null) is string problem)
                return ServiceResult<ProcessGroupsDto>.Fail(problem);
            await groupRepository.AddAsync(new TemplateWorkflowGroup
            {
                Id = Guid.NewGuid(),
                Name = request.Name.Trim(),
                Sortorder = groups.Count == 0 ? 0 : groups.Max(g => g.Sortorder) + 1,
                Createdat = DateTime.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<ProcessGroupsDto>.Success(await ListAsync(null, true));
        }

        public async Task<ServiceResult<ProcessGroupsDto>> RenameAsync(Guid id, SaveProcessGroupRequest request)
        {
            if (await ManageProblemAsync() is { } denied)
                return denied;
            var groups = await groupRepository.GetAllAsync();
            var group = groups.FirstOrDefault(g => g.Id == id);
            if (group is null)
                return ServiceResult<ProcessGroupsDto>.Fail(Text.Of("processGroups.groupNotFound"), HttpStatusCode.NotFound);
            if (NameProblem(request.Name, groups, id) is string problem)
                return ServiceResult<ProcessGroupsDto>.Fail(problem);
            group.Name = request.Name.Trim();
            groupRepository.Update(group);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<ProcessGroupsDto>.Success(await ListAsync(null, true));
        }

        public async Task<ServiceResult<ProcessGroupsDto>> OrderAsync(OrderProcessGroupsRequest request)
        {
            if (await ManageProblemAsync() is { } denied)
                return denied;
            var groups = await groupRepository.GetAllAsync();
            if (request.Ids.Count != groups.Count || request.Ids.Distinct().Count() != groups.Count || groups.Any(g => !request.Ids.Contains(g.Id)))
                return ServiceResult<ProcessGroupsDto>.Fail(Text.Of("processGroups.orderEveryGroupOnce"));
            foreach (var group in groups)
            {
                var order = request.Ids.IndexOf(group.Id);
                if (group.Sortorder == order)
                    continue;
                group.Sortorder = order;
                groupRepository.Update(group);
            }
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<ProcessGroupsDto>.Success(await ListAsync(null, true));
        }

        public async Task<ServiceResult<ProcessGroupsDto>> DeleteAsync(Guid id)
        {
            if (await ManageProblemAsync() is { } denied)
                return denied;
            var group = await groupRepository.GetByIdAsync(id);
            if (group is null)
                return ServiceResult<ProcessGroupsDto>.Fail(Text.Of("processGroups.groupNotFound"), HttpStatusCode.NotFound);
            var count = templateRepository.Where(t => t.Groupid == id).Count();
            if (count > 0)
                return ServiceResult<ProcessGroupsDto>.Fail(count == 1
                    ? Text.Of("processGroups.hasProcessOne", new { name = group.Name })
                    : Text.Of("processGroups.hasProcessMany", new { name = group.Name, count }));
            groupRepository.Delete(group);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<ProcessGroupsDto>.Success(await ListAsync(null, true));
        }

        public async Task<ServiceResult<ProcessGroupsDto>> SetProcessGroupAsync(Guid templateId, SetProcessGroupRequest request)
        {
            if (await ManageProblemAsync() is { } denied)
                return denied;
            var template = await templateRepository.GetByIdAsync(templateId);
            if (template is null || template.Isdeleted)
                return ServiceResult<ProcessGroupsDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (request.GroupId is Guid groupId && await groupRepository.GetByIdAsync(groupId) is null)
                return ServiceResult<ProcessGroupsDto>.Fail(Text.Of("processGroups.groupNotFoundReload"), HttpStatusCode.NotFound);
            if (template.Groupid != request.GroupId)
            {
                template.Groupid = request.GroupId;
                templateRepository.Update(template);
                await unitOfWork.SaveChangesAsync();
            }
            return ServiceResult<ProcessGroupsDto>.Success(await ListAsync(templateId, true));
        }

        // ---- Inside ---------------------------------------------------------------------------------

        private async Task<ProcessGroupsDto> ListAsync(Guid? templateId, bool canManage)
        {
            var groups = await groupRepository.GetAllAsync();
            var counts = templateRepository.Where(t => !t.Isdeleted && t.Groupid != null)
                .GroupBy(t => t.Groupid).Select(g => new { Id = g.Key, Count = g.Count() }).ToList();
            Guid? processGroup = templateId is Guid id ? (await templateRepository.GetByIdAsync(id))?.Groupid : null;
            return new ProcessGroupsDto
            {
                Groups = groups.OrderBy(g => g.Sortorder).ThenBy(g => g.Name)
                    .Select(g => new ProcessGroupDto { Id = g.Id, Name = g.Name, ProcessCount = counts.FirstOrDefault(c => c.Id == g.Id)?.Count ?? 0 })
                    .ToList(),
                ProcessGroupId = processGroup,
                CanManage = canManage
            };
        }

        private static string? NameProblem(string? name, IEnumerable<TemplateWorkflowGroup> groups, Guid? self)
        {
            var trimmed = name?.Trim() ?? "";
            if (trimmed.Length == 0)
                return Text.Of("processGroups.giveName");
            if (trimmed.Length > NameLength)
                return Text.Of("processGroups.nameTooLong", new { max = NameLength });
            if (groups.Any(g => g.Id != self && string.Equals(g.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
                return Text.Of("processGroups.nameTaken", new { name = trimmed });
            return null;
        }

        private async Task<ServiceResult<ProcessGroupsDto>?> ManageProblemAsync()
        {
            var (_, canManage) = await RightsAsync();
            return canManage ? null : ServiceResult<ProcessGroupsDto>.Fail(Text.Of("processGroups.onlyAdmin"), HttpStatusCode.Forbidden);
        }

        private static ServiceResult<ProcessGroupsDto> Forbidden() =>
            ServiceResult<ProcessGroupsDto>.Fail(Text.Of("common.notAllowed"), HttpStatusCode.Forbidden);

        // Who designs processes sees the groups; administrators change them (as the process settings: VersionAdminService).
        private async Task<(bool CanSee, bool CanManage)> RightsAsync()
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            if (user is null)
                return (false, false);
            var grants = await permissionResolver.LoadAsync();
            var admin = grants.Has(user, PermissionCodes.Admin);
            return (admin || grants.Has(user, PermissionCodes.WorkflowDesign), admin);
        }
    }
}
