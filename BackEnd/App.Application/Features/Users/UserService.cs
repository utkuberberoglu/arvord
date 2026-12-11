using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Users;
using App.Application.Features.Organization;
using App.Application.Features.Processes;
using App.Application.Features.Users.Create;
using App.Application.Features.Users.Dto;
using App.Application.Features.Users.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Users
{
    // A change or a delete goes by the Organization screen's rules (OrganizationService, the administrator guard).
    public class UserService(IUserRepository userRepository, IOrganizationService organization, IProcessDataStore database, IUnitOfWork unitOfWork) : IUserService
    {
       
        public async Task<ServiceResult<List<UserDto>>> GetAllListAsync()
        {
            var user = await userRepository.GetAllAsync();
            var userAsDto = user.Select(x => x.ToUserDto()).ToList();
            return ServiceResult<List<UserDto>>.Success(userAsDto);
        }

        public async Task<ServiceResult<List<UserDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var user = await userRepository.GetAllPagedAsync(pageNumber, pageSize);
            var userAsDto = user.Select(x => x.ToUserDto()).ToList();
            return ServiceResult<List<UserDto>>.Success(userAsDto);
        }

        public async Task<ServiceResult<UserDto>> GetByIdAsync(Guid? id)
        {
            var user = await userRepository.GetByIdAsync(id);
            if (user is null)
                return ServiceResult<UserDto>.Fail("User not found", HttpStatusCode.NotFound);

            var userAsDto = user.ToUserDto();
            return ServiceResult<UserDto>.Success(userAsDto)!;
        }

        public async Task<ServiceResult<CreateUserResponse>> CreateAsync(CreateUserRequest request)
        {
            var user = request.ToUser();
            user.Actor = Actor.Person(DateTime.UtcNow); // the person's number comes from their actor
            user.Passwordhash = null;                   // a password only through a sign-in link
            user.RenewSecurityStamp();
            await userRepository.AddAsync(user);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreateUserResponse>.SuccessAsCreated(new CreateUserResponse(user.Id), $"api/user/{{user.Id}}");
        }

        // Restored first when the request brings the person back, then their fields, then deleted when it deletes them.
        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdateUserRequest request)
        {
            var user = await userRepository.GetByIdAsync(id);
            if (user is null)
                return ServiceResult.Fail("User not found", HttpStatusCode.NotFound);

            var (restore, delete) = (user.Isdeleted && !request.IsDeleted, !user.Isdeleted && request.IsDeleted);
            return await OrganizationChanges.RunAsync(database,
                restore ? () => organization.RestoreUserAsync(user.Id) : null,
                () => organization.UpdateUserAsync(user.Id, new SaveUserRequest(request.FirstName, request.LastName, request.Email, request.PositionId)),
                delete ? () => organization.DeleteUserAsync(user.Id) : null);
        }

        // A soft delete, as on the Organization screen: not the last administrator, nor someone a department or a step needs.
        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            if (id is not Guid userId)
                return ServiceResult.Fail("User not found", HttpStatusCode.NotFound);
            return ServiceResult.Of(await organization.DeleteUserAsync(userId));
        }
       public async Task<ServiceResult<UserWithDepartmentsDto>> GetDepartmentsAsync(Guid? Id)
       {
           var user = await userRepository.GetDepartmentsAsync(Id);
           if (user is null)
           {
               return ServiceResult<UserWithDepartmentsDto>.Fail("User Can Found", HttpStatusCode.NotFound);
           }
           var userAsDto = user.ToUserWithDepartmentsDto();
           return ServiceResult<UserWithDepartmentsDto>.Success(userAsDto);
       }
       
       public async Task<ServiceResult<List<UserWithDepartmentsDto>>> GetDepartmentsAsync()
       {
           var user = await userRepository.GetDepartmentsAsync();
           var userAsDto = user.Select(x => x.ToUserWithDepartmentsDto()).ToList();
           return ServiceResult<List<UserWithDepartmentsDto>>.Success(userAsDto);
       }
       
       
       public async Task<ServiceResult<UserWithPositionDto>> GetPositionAsync(Guid? Id)
       {
           var user = await userRepository.GetPositionAsync(Id);
           if (user is null)
           {
               return ServiceResult<UserWithPositionDto>.Fail("User Can Found", HttpStatusCode.NotFound);
           }
           var userAsDto = user.ToUserWithPositionDto();
           return ServiceResult<UserWithPositionDto>.Success(userAsDto);
       }
       
       public async Task<ServiceResult<List<UserWithPositionDto>>> GetPositionAsync()
       {
           var user = await userRepository.GetPositionAsync();
           var userAsDto = user.Select(x => x.ToUserWithPositionDto()).ToList();
           return ServiceResult<List<UserWithPositionDto>>.Success(userAsDto);
       }

    }
}