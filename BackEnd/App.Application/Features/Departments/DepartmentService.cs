using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Departments;
using App.Application.Features.Organization;
using App.Application.Features.Processes;
using App.Application.Features.Departments.Create;
using App.Application.Features.Departments.Dto;
using App.Application.Features.Departments.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Departments
{
    // A change or a delete goes by the Organization screen's rules (OrganizationService, the administrator guard).
    public class DepartmentService(IDepartmentRepository departmentRepository, IOrganizationService organization, IProcessDataStore database, IUnitOfWork unitOfWork) : IDepartmentService
    {
       
        public async Task<ServiceResult<List<DepartmentDto>>> GetAllListAsync()
        {
            var department = await departmentRepository.GetAllAsync();
            var departmentAsDto = department.Select(x => x.ToDepartmentDto()).ToList();
            return ServiceResult<List<DepartmentDto>>.Success(departmentAsDto);
        }

        public async Task<ServiceResult<List<DepartmentDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var department = await departmentRepository.GetAllPagedAsync(pageNumber, pageSize);
            var departmentAsDto = department.Select(x => x.ToDepartmentDto()).ToList();
            return ServiceResult<List<DepartmentDto>>.Success(departmentAsDto);
        }

        public async Task<ServiceResult<DepartmentDto>> GetByIdAsync(Guid? id)
        {
            var department = await departmentRepository.GetByIdAsync(id);
            if (department is null)
                return ServiceResult<DepartmentDto>.Fail("Department not found", HttpStatusCode.NotFound);

            var departmentAsDto = department.ToDepartmentDto();
            return ServiceResult<DepartmentDto>.Success(departmentAsDto)!;
        }

        public async Task<ServiceResult<CreateDepartmentResponse>> CreateAsync(CreateDepartmentRequest request)
        {
            var department = request.ToDepartment();
            await departmentRepository.AddAsync(department);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreateDepartmentResponse>.SuccessAsCreated(new CreateDepartmentResponse(department.Id), $"api/department/{{department.Id}}");
        }

        // Restored first when the request brings the department back, then its fields, then deleted when it deletes it.
        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdateDepartmentRequest request)
        {
            var department = await departmentRepository.GetByIdAsync(id);
            if (department is null)
                return ServiceResult.Fail("Department not found", HttpStatusCode.NotFound);

            var (restore, delete) = (department.Isdeleted && !request.IsDeleted, !department.Isdeleted && request.IsDeleted);
            return await OrganizationChanges.RunAsync(database,
                restore ? () => organization.RestoreDepartmentAsync(department.Id) : null,
                () => organization.UpdateDepartmentAsync(department.Id, new SaveDepartmentRequest(request.Name, request.ParentDepartmentId, request.ManagerUserId)),
                delete ? () => organization.DeleteDepartmentAsync(department.Id) : null);
        }

        // A soft delete, as on the Organization screen: never the top department, nor one with positions or sub-departments, nor one a step needs.
        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            if (id is not Guid departmentId)
                return ServiceResult.Fail("Department not found", HttpStatusCode.NotFound);
            return ServiceResult.Of(await organization.DeleteDepartmentAsync(departmentId));
        }
       
       public async Task<ServiceResult<DepartmentWithUserDto>> GetUserAsync(Guid? Id)
       {
           var department = await departmentRepository.GetUserAsync(Id);
           if (department is null)
           {
               return ServiceResult<DepartmentWithUserDto>.Fail("Department Can Found", HttpStatusCode.NotFound);
           }
           var departmentAsDto = department.ToDepartmentWithUserDto();
           return ServiceResult<DepartmentWithUserDto>.Success(departmentAsDto);
       }
       
       public async Task<ServiceResult<List<DepartmentWithUserDto>>> GetUserAsync()
       {
           var department = await departmentRepository.GetUserAsync();
           var departmentAsDto = department.Select(x => x.ToDepartmentWithUserDto()).ToList();
           return ServiceResult<List<DepartmentWithUserDto>>.Success(departmentAsDto);
       }
       public async Task<ServiceResult<DepartmentWithInverseParentDepartmentNavigationDto>> GetInverseParentDepartmentNavigationAsync(Guid? Id)
       {
           var department = await departmentRepository.GetInverseParentDepartmentNavigationAsync(Id);
           if (department is null)
           {
               return ServiceResult<DepartmentWithInverseParentDepartmentNavigationDto>.Fail("Department Can Found", HttpStatusCode.NotFound);
           }
           var departmentAsDto = department.ToDepartmentWithInverseParentDepartmentNavigationDto();
           return ServiceResult<DepartmentWithInverseParentDepartmentNavigationDto>.Success(departmentAsDto);
       }
       
       public async Task<ServiceResult<List<DepartmentWithInverseParentDepartmentNavigationDto>>> GetInverseParentDepartmentNavigationAsync()
       {
           var department = await departmentRepository.GetInverseParentDepartmentNavigationAsync();
           var departmentAsDto = department.Select(x => x.ToDepartmentWithInverseParentDepartmentNavigationDto()).ToList();
           return ServiceResult<List<DepartmentWithInverseParentDepartmentNavigationDto>>.Success(departmentAsDto);
       }
       public async Task<ServiceResult<DepartmentWithParentDepartmentIdNavigationDto>> GetParentDepartmentIdNavigationAsync(Guid? Id)
       {
           var department = await departmentRepository.GetParentDepartmentIdNavigationAsync(Id);
           if (department is null)
           {
               return ServiceResult<DepartmentWithParentDepartmentIdNavigationDto>.Fail("Department Can Found", HttpStatusCode.NotFound);
           }
           var departmentAsDto = department.ToDepartmentWithParentDepartmentIdNavigationDto();
           return ServiceResult<DepartmentWithParentDepartmentIdNavigationDto>.Success(departmentAsDto);
       }
       
       public async Task<ServiceResult<List<DepartmentWithParentDepartmentIdNavigationDto>>> GetParentDepartmentIdNavigationAsync()
       {
           var department = await departmentRepository.GetParentDepartmentIdNavigationAsync();
           var departmentAsDto = department.Select(x => x.ToDepartmentWithParentDepartmentIdNavigationDto()).ToList();
           return ServiceResult<List<DepartmentWithParentDepartmentIdNavigationDto>>.Success(departmentAsDto);
       }
       public async Task<ServiceResult<DepartmentWithPositionsDto>> GetPositionsAsync(Guid? Id)
       {
           var department = await departmentRepository.GetPositionsAsync(Id);
           if (department is null)
           {
               return ServiceResult<DepartmentWithPositionsDto>.Fail("Department Can Found", HttpStatusCode.NotFound);
           }
           var departmentAsDto = department.ToDepartmentWithPositionsDto();
           return ServiceResult<DepartmentWithPositionsDto>.Success(departmentAsDto);
       }
       
       public async Task<ServiceResult<List<DepartmentWithPositionsDto>>> GetPositionsAsync()
       {
           var department = await departmentRepository.GetPositionsAsync();
           var departmentAsDto = department.Select(x => x.ToDepartmentWithPositionsDto()).ToList();
           return ServiceResult<List<DepartmentWithPositionsDto>>.Success(departmentAsDto);
       }
       
    }
}