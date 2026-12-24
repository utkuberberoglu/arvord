using App.Application.Features.Users.Create;
using App.Application.Features.Users.Dto;
using App.Application.Features.Users.Update;
namespace App.Application.Features.Users
{
    public interface IUserService
    {
        Task<ServiceResult<UserDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<UserDto>>> GetAllListAsync();
        Task<ServiceResult<List<UserDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreateUserResponse>> CreateAsync(CreateUserRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdateUserRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<UserWithDepartmentsDto>> GetDepartmentsAsync(Guid? Id);
        Task<ServiceResult<List<UserWithDepartmentsDto>>> GetDepartmentsAsync();
        Task<ServiceResult<UserWithPositionDto>> GetPositionAsync(Guid? Id);
        Task<ServiceResult<List<UserWithPositionDto>>> GetPositionAsync();
    }
}