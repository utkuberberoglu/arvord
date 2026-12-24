using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Positions;
using App.Application.Features.Organization;
using App.Application.Features.Processes;
using App.Application.Features.Positions.Create;
using App.Application.Features.Positions.Dto;
using App.Application.Features.Positions.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Positions
{
    // A change or a delete goes by the Organization screen's rules (OrganizationService, the administrator guard).
    public class PositionService(IPositionRepository positionRepository, IOrganizationService organization, IProcessDataStore database, IUnitOfWork unitOfWork) : IPositionService
    {
       
        public async Task<ServiceResult<List<PositionDto>>> GetAllListAsync()
        {
            var position = await positionRepository.GetAllAsync();
            var positionAsDto = position.Select(x => x.ToPositionDto()).ToList();
            return ServiceResult<List<PositionDto>>.Success(positionAsDto);
        }

        public async Task<ServiceResult<List<PositionDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var position = await positionRepository.GetAllPagedAsync(pageNumber, pageSize);
            var positionAsDto = position.Select(x => x.ToPositionDto()).ToList();
            return ServiceResult<List<PositionDto>>.Success(positionAsDto);
        }

        public async Task<ServiceResult<PositionDto>> GetByIdAsync(Guid? id)
        {
            var position = await positionRepository.GetByIdAsync(id);
            if (position is null)
                return ServiceResult<PositionDto>.Fail("Position not found", HttpStatusCode.NotFound);

            var positionAsDto = position.ToPositionDto();
            return ServiceResult<PositionDto>.Success(positionAsDto)!;
        }

        public async Task<ServiceResult<CreatePositionResponse>> CreateAsync(CreatePositionRequest request)
        {
            var position = request.ToPosition();
            await positionRepository.AddAsync(position);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreatePositionResponse>.SuccessAsCreated(new CreatePositionResponse(position.Id), $"api/position/{{position.Id}}");
        }

        // Restored first when the request brings the position back, then its fields, then deleted when it deletes it.
        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdatePositionRequest request)
        {
            var position = await positionRepository.GetByIdAsync(id);
            if (position is null)
                return ServiceResult.Fail("Position not found", HttpStatusCode.NotFound);

            var (restore, delete) = (position.Isdeleted && !request.IsDeleted, !position.Isdeleted && request.IsDeleted);
            return await OrganizationChanges.RunAsync(database,
                restore ? () => organization.RestorePositionAsync(position.Id) : null,
                () => organization.UpdatePositionAsync(position.Id, new SavePositionRequest(request.Name, request.DepartmentId, request.ManagerPositionId)),
                delete ? () => organization.DeletePositionAsync(position.Id) : null);
        }

        // A soft delete, as on the Organization screen: never the Administrator position, nor one people, other positions or a step need.
        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            if (id is not Guid positionId)
                return ServiceResult.Fail("Position not found", HttpStatusCode.NotFound);
            return ServiceResult.Of(await organization.DeletePositionAsync(positionId));
        }
       
       public async Task<ServiceResult<PositionWithDepartmentDto>> GetDepartmentAsync(Guid? Id)
       {
           var position = await positionRepository.GetDepartmentAsync(Id);
           if (position is null)
           {
               return ServiceResult<PositionWithDepartmentDto>.Fail("Position Can Found", HttpStatusCode.NotFound);
           }
           var positionAsDto = position.ToPositionWithDepartmentDto();
           return ServiceResult<PositionWithDepartmentDto>.Success(positionAsDto);
       }
       
       public async Task<ServiceResult<List<PositionWithDepartmentDto>>> GetDepartmentAsync()
       {
           var position = await positionRepository.GetDepartmentAsync();
           var positionAsDto = position.Select(x => x.ToPositionWithDepartmentDto()).ToList();
           return ServiceResult<List<PositionWithDepartmentDto>>.Success(positionAsDto);
       }
       public async Task<ServiceResult<PositionWithInverseManagerPositionNavigationDto>> GetInverseManagerPositionNavigationAsync(Guid? Id)
       {
           var position = await positionRepository.GetInverseManagerPositionNavigationAsync(Id);
           if (position is null)
           {
               return ServiceResult<PositionWithInverseManagerPositionNavigationDto>.Fail("Position Can Found", HttpStatusCode.NotFound);
           }
           var positionAsDto = position.ToPositionWithInverseManagerPositionNavigationDto();
           return ServiceResult<PositionWithInverseManagerPositionNavigationDto>.Success(positionAsDto);
       }
       
       public async Task<ServiceResult<List<PositionWithInverseManagerPositionNavigationDto>>> GetInverseManagerPositionNavigationAsync()
       {
           var position = await positionRepository.GetInverseManagerPositionNavigationAsync();
           var positionAsDto = position.Select(x => x.ToPositionWithInverseManagerPositionNavigationDto()).ToList();
           return ServiceResult<List<PositionWithInverseManagerPositionNavigationDto>>.Success(positionAsDto);
       }
       public async Task<ServiceResult<PositionWithManagerPositionIdNavigationDto>> GetManagerPositionIdNavigationAsync(Guid? Id)
       {
           var position = await positionRepository.GetManagerPositionIdNavigationAsync(Id);
           if (position is null)
           {
               return ServiceResult<PositionWithManagerPositionIdNavigationDto>.Fail("Position Can Found", HttpStatusCode.NotFound);
           }
           var positionAsDto = position.ToPositionWithManagerPositionIdNavigationDto();
           return ServiceResult<PositionWithManagerPositionIdNavigationDto>.Success(positionAsDto);
       }
       
       public async Task<ServiceResult<List<PositionWithManagerPositionIdNavigationDto>>> GetManagerPositionIdNavigationAsync()
       {
           var position = await positionRepository.GetManagerPositionIdNavigationAsync();
           var positionAsDto = position.Select(x => x.ToPositionWithManagerPositionIdNavigationDto()).ToList();
           return ServiceResult<List<PositionWithManagerPositionIdNavigationDto>>.Success(positionAsDto);
       }
       
       public async Task<ServiceResult<PositionWithUsersDto>> GetUsersAsync(Guid? Id)
       {
           var position = await positionRepository.GetUsersAsync(Id);
           if (position is null)
           {
               return ServiceResult<PositionWithUsersDto>.Fail("Position Can Found", HttpStatusCode.NotFound);
           }
           var positionAsDto = position.ToPositionWithUsersDto();
           return ServiceResult<PositionWithUsersDto>.Success(positionAsDto);
       }
       
       public async Task<ServiceResult<List<PositionWithUsersDto>>> GetUsersAsync()
       {
           var position = await positionRepository.GetUsersAsync();
           var positionAsDto = position.Select(x => x.ToPositionWithUsersDto()).ToList();
           return ServiceResult<List<PositionWithUsersDto>>.Success(positionAsDto);
       }

    }
}