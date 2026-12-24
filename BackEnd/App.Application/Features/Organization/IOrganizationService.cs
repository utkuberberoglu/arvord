using App.Application.Features.Organization.Dto;

namespace App.Application.Features.Organization
{
    /// <summary>
    /// The organization screen: one read, and changes that each return the fresh organization
    /// so the screen re-renders from server state in a single round trip.
    /// </summary>
    public interface IOrganizationService
    {
        Task<ServiceResult<OrganizationDto>> GetAsync();

        Task<ServiceResult<OrganizationDto>> CreateDepartmentAsync(SaveDepartmentRequest request);
        Task<ServiceResult<OrganizationDto>> UpdateDepartmentAsync(Guid id, SaveDepartmentRequest request);
        Task<ServiceResult<OrganizationDto>> RemoveDepartmentFromChartAsync(Guid id);
        Task<ServiceResult<OrganizationDto>> DeleteDepartmentAsync(Guid id);
        Task<ServiceResult<OrganizationDto>> RestoreDepartmentAsync(Guid id);

        Task<ServiceResult<OrganizationDto>> CreatePositionAsync(SavePositionRequest request);
        Task<ServiceResult<OrganizationDto>> UpdatePositionAsync(Guid id, SavePositionRequest request);
        Task<ServiceResult<OrganizationDto>> RemovePositionFromChartAsync(Guid id);
        Task<ServiceResult<OrganizationDto>> DeletePositionAsync(Guid id);
        Task<ServiceResult<OrganizationDto>> RestorePositionAsync(Guid id);

        Task<ServiceResult<OrganizationDto>> CreateUserAsync(SaveUserRequest request);
        Task<ServiceResult<OrganizationDto>> UpdateUserAsync(Guid id, SaveUserRequest request);
        Task<ServiceResult<OrganizationDto>> DeleteUserAsync(Guid id);
        Task<ServiceResult<OrganizationDto>> RestoreUserAsync(Guid id);

        Task<ServiceResult<OrganizationDto>> MoveUserAsync(Guid userId, MoveUserRequest request);
        Task<ServiceResult<OrganizationDto>> SetPositionManagerAsync(Guid positionId, SetPositionManagerRequest request);
        Task<ServiceResult<OrganizationDto>> SetPositionDepartmentAsync(Guid positionId, SetPositionDepartmentRequest request);
    }
}
