using App.Application.Features.Departments.Create;
using App.Application.Features.Departments.Dto;
using App.Application.Features.Departments.Update;
namespace App.Application.Features.Departments
{
    public interface IDepartmentService
    {
        Task<ServiceResult<DepartmentDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<DepartmentDto>>> GetAllListAsync();
        Task<ServiceResult<List<DepartmentDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreateDepartmentResponse>> CreateAsync(CreateDepartmentRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdateDepartmentRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<DepartmentWithUserDto>> GetUserAsync(Guid? Id);
        Task<ServiceResult<List<DepartmentWithUserDto>>> GetUserAsync();
        Task<ServiceResult<DepartmentWithInverseParentDepartmentNavigationDto>> GetInverseParentDepartmentNavigationAsync(Guid? Id);
        Task<ServiceResult<List<DepartmentWithInverseParentDepartmentNavigationDto>>> GetInverseParentDepartmentNavigationAsync();
        Task<ServiceResult<DepartmentWithParentDepartmentIdNavigationDto>> GetParentDepartmentIdNavigationAsync(Guid? Id);
        Task<ServiceResult<List<DepartmentWithParentDepartmentIdNavigationDto>>> GetParentDepartmentIdNavigationAsync();
        Task<ServiceResult<DepartmentWithPositionsDto>> GetPositionsAsync(Guid? Id);
        Task<ServiceResult<List<DepartmentWithPositionsDto>>> GetPositionsAsync();
    }
}