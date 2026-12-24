using App.Application.Features.Positions.Create;
using App.Application.Features.Positions.Dto;
using App.Application.Features.Positions.Update;
namespace App.Application.Features.Positions
{
    public interface IPositionService
    {
        Task<ServiceResult<PositionDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<PositionDto>>> GetAllListAsync();
        Task<ServiceResult<List<PositionDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreatePositionResponse>> CreateAsync(CreatePositionRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdatePositionRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<PositionWithDepartmentDto>> GetDepartmentAsync(Guid? Id);
        Task<ServiceResult<List<PositionWithDepartmentDto>>> GetDepartmentAsync();
        Task<ServiceResult<PositionWithInverseManagerPositionNavigationDto>> GetInverseManagerPositionNavigationAsync(Guid? Id);
        Task<ServiceResult<List<PositionWithInverseManagerPositionNavigationDto>>> GetInverseManagerPositionNavigationAsync();
        Task<ServiceResult<PositionWithManagerPositionIdNavigationDto>> GetManagerPositionIdNavigationAsync(Guid? Id);
        Task<ServiceResult<List<PositionWithManagerPositionIdNavigationDto>>> GetManagerPositionIdNavigationAsync();
        Task<ServiceResult<PositionWithUsersDto>> GetUsersAsync(Guid? Id);
        Task<ServiceResult<List<PositionWithUsersDto>>> GetUsersAsync();
    }
}