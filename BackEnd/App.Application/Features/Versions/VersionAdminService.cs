using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Versions
{
    /// <summary>A process's state and versions, and whether the caller may change the state (administrators).</summary>
    public record ProcessVersionsDto
    {
        public ProcessStateDto State { get; set; } = new();
        public List<VersionDto> Versions { get; set; } = new();
        public bool CanManage { get; set; }
    }

    /// <summary>
    /// Active: new requests start on VersionId (null: the version already chosen). Passive: no new request,
    /// the chosen version stays (VersionId, when given, is chosen for later).
    /// </summary>
    public record SetProcessStateRequest(string Status, Guid? VersionId);

    public interface IVersionAdminService
    {
        Task<ServiceResult<ProcessVersionsDto>> GetAsync(Guid templateId);
        Task<ServiceResult<ProcessVersionsDto>> SetStateAsync(Guid templateId, SetProcessStateRequest request);
    }

    /// <summary>
    /// The process settings: designers and administrators see a process's state and versions; only
    /// administrators take it live, choose its version, stop or resume it. The designer only saves versions.
    /// </summary>
    public class VersionAdminService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        ITemplateWorkflowRepository templateRepository,
        IWorkflowInstanceRepository instanceRepository,
        IDesignVersions versions) : IVersionAdminService
    {
        public async Task<ServiceResult<ProcessVersionsDto>> GetAsync(Guid templateId)
        {
            var (canSee, canManage) = await RightsAsync(templateId);
            if (!canSee)
                return ServiceResult<ProcessVersionsDto>.Fail(Text.Of("common.notAllowed"), HttpStatusCode.Forbidden);
            // What the requests on each version are doing (counted, not kept): a version to switch to is
            // chosen knowing who is still on it.
            var counts = instanceRepository.Where(i => i.Templateworkflowid == templateId && i.Templateworkflowversionid != null)
                .GroupBy(i => new { i.Templateworkflowversionid, Running = i.Status == InstanceStatus.Running })
                .Select(g => new { g.Key.Templateworkflowversionid, g.Key.Running, Count = g.Count() })
                .ToList();
            var list = await versions.ListAsync(templateId);
            foreach (var version in list)
            {
                version.RunningCount = counts.Where(c => c.Templateworkflowversionid == version.Id && c.Running).Sum(c => c.Count);
                version.FinishedCount = counts.Where(c => c.Templateworkflowversionid == version.Id && !c.Running).Sum(c => c.Count);
            }
            if (await templateRepository.GetDesignAsync(templateId) is not { } design)
                return ServiceResult<ProcessVersionsDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            return ServiceResult<ProcessVersionsDto>.Success(new ProcessVersionsDto
            {
                State = versions.StateOf(design),
                Versions = list,
                CanManage = canManage
            });
        }

        public async Task<ServiceResult<ProcessVersionsDto>> SetStateAsync(Guid templateId, SetProcessStateRequest request)
        {
            var (_, canManage) = await RightsAsync(templateId);
            if (!canManage)
                return ServiceResult<ProcessVersionsDto>.Fail(Text.Of("versions.onlyAdmin"), HttpStatusCode.Forbidden);
            if (!Enum.TryParse<TemplateStatus>(request.Status, out var status))
                return ServiceResult<ProcessVersionsDto>.Fail(Text.Of("versions.unknownState", new { state = request.Status }));
            var problem = await versions.SetStateAsync(templateId, status, request.VersionId);
            return problem is null
                ? await GetAsync(templateId)
                : ServiceResult<ProcessVersionsDto>.Fail(problem);
        }

        // Seeing: whoever may design this process (its own rule when it has one, else the general one; administrators always).
        private async Task<(bool CanSee, bool CanManage)> RightsAsync(Guid templateId)
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            if (user is null)
                return (false, false);
            var grants = await permissionResolver.LoadAsync();
            var admin = grants.Has(user, PermissionCodes.Admin);
            return (admin || grants.Has(user, PermissionCodes.WorkflowDesign, templateId), admin);
        }
    }
}
