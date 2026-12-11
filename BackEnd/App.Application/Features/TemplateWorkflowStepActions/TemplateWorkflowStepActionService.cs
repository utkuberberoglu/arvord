using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Application.Features.TemplateWorkflowStepActions;
using App.Application.Features.TemplateWorkflowStepActions.Create;
using App.Application.Features.TemplateWorkflowStepActions.Dto;
using App.Application.Features.TemplateWorkflowStepActions.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.TemplateWorkflowStepActions
{
    // The scaffold endpoints of the design tables are the designers' (workflow.design; the controller's RequireDesign for the
    // row in the address, here for the step a request names): a list holds only the actions of processes the caller may
    // design, and an action is deleted by the designer's own rules.
    public class TemplateWorkflowStepActionService(
        ITemplateWorkflowStepActionRepository templateWorkflowStepActionRepository,
        IDesignAccess designAccess,
        IDesignerService designerService,
        IUnitOfWork unitOfWork) : ITemplateWorkflowStepActionService
    {
       
        public async Task<ServiceResult<List<TemplateWorkflowStepActionDto>>> GetAllListAsync()
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflowStepAction = (await templateWorkflowStepActionRepository.GetAllAsync()).Where(a => rights.Step(a.Templateworkflowstepid));
            var templateWorkflowStepActionAsDto = templateWorkflowStepAction.Select(x => x.ToTemplateWorkflowStepActionDto()).ToList();
            return ServiceResult<List<TemplateWorkflowStepActionDto>>.Success(templateWorkflowStepActionAsDto);
        }

        public async Task<ServiceResult<List<TemplateWorkflowStepActionDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflowStepAction = (await templateWorkflowStepActionRepository.GetAllAsync()).Where(a => rights.Step(a.Templateworkflowstepid))
                .Skip((pageNumber - 1) * pageSize).Take(pageSize);
            var templateWorkflowStepActionAsDto = templateWorkflowStepAction.Select(x => x.ToTemplateWorkflowStepActionDto()).ToList();
            return ServiceResult<List<TemplateWorkflowStepActionDto>>.Success(templateWorkflowStepActionAsDto);
        }

        public async Task<ServiceResult<TemplateWorkflowStepActionDto>> GetByIdAsync(Guid? id)
        {
            var templateWorkflowStepAction = await templateWorkflowStepActionRepository.GetByIdAsync(id);
            if (templateWorkflowStepAction is null)
                return ServiceResult<TemplateWorkflowStepActionDto>.Fail("TemplateWorkflowStepAction not found", HttpStatusCode.NotFound);

            var templateWorkflowStepActionAsDto = templateWorkflowStepAction.ToTemplateWorkflowStepActionDto();
            return ServiceResult<TemplateWorkflowStepActionDto>.Success(templateWorkflowStepActionAsDto)!;
        }

        public async Task<ServiceResult<CreateTemplateWorkflowStepActionResponse>> CreateAsync(CreateTemplateWorkflowStepActionRequest request)
        {
            if (!await designAccess.CanDesignAsync(DesignTarget.Step, request.TemplateWorkflowStepId))
                return ServiceResult<CreateTemplateWorkflowStepActionResponse>.Fail(DesignAccess.NotAllowed, HttpStatusCode.Forbidden);
            var templateWorkflowStepAction = request.ToTemplateWorkflowStepAction();
            await templateWorkflowStepActionRepository.AddAsync(templateWorkflowStepAction);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreateTemplateWorkflowStepActionResponse>.SuccessAsCreated(new CreateTemplateWorkflowStepActionResponse(templateWorkflowStepAction.Id), $"api/templateworkflowstepaction/{{templateWorkflowStepAction.Id}}");
        }

        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowStepActionRequest request)
        {
            var templateWorkflowStepAction = await templateWorkflowStepActionRepository.GetByIdAsync(id);
            if (templateWorkflowStepAction is null)
                return ServiceResult.Fail("TemplateWorkflowStepAction not found", HttpStatusCode.NotFound);
            // The step it belongs to afterwards must be one the caller may design too.
            if (!await designAccess.CanDesignAsync(DesignTarget.Step, request.TemplateWorkflowStepId))
                return ServiceResult.Fail(DesignAccess.NotAllowed, HttpStatusCode.Forbidden);

            request.ApplyTo(templateWorkflowStepAction);
            templateWorkflowStepActionRepository.Update(templateWorkflowStepAction);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }


        // As the designer deletes it: not one processes have taken, a scheduled start takes or a saved version has.
        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            if (id is not Guid actionId)
                return ServiceResult.Fail("TemplateWorkflowStepAction not found", HttpStatusCode.NotFound);
            return ServiceResult.Of(await designerService.DeleteActionAsync(actionId));
        }
       public async Task<ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>> GetTemplateWorkflowStepAsync(Guid? Id)
       {
           var templateWorkflowStepAction = await templateWorkflowStepActionRepository.GetTemplateWorkflowStepAsync(Id);
           if (templateWorkflowStepAction is null)
           {
               return ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>.Fail("TemplateWorkflowStepAction Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowStepActionAsDto = templateWorkflowStepAction.ToTemplateWorkflowStepActionWithTemplateWorkflowStepDto();
           return ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>.Success(templateWorkflowStepActionAsDto);
       }
       
       public async Task<ServiceResult<List<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>>> GetTemplateWorkflowStepAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowStepAction = (await templateWorkflowStepActionRepository.GetTemplateWorkflowStepAsync()).Where(x => x is not null && rights.Step(x.Templateworkflowstepid));
           var templateWorkflowStepActionAsDto = templateWorkflowStepAction.Select(x => x!.ToTemplateWorkflowStepActionWithTemplateWorkflowStepDto()).ToList();
           return ServiceResult<List<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>>.Success(templateWorkflowStepActionAsDto);
       }
       public async Task<ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>> GetTemplateWorkflowTransitionsAsync(Guid? Id)
       {
           var templateWorkflowStepAction = await templateWorkflowStepActionRepository.GetTemplateWorkflowTransitionsAsync(Id);
           if (templateWorkflowStepAction is null)
           {
               return ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>.Fail("TemplateWorkflowStepAction Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowStepActionAsDto = templateWorkflowStepAction.ToTemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto();
           return ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>.Success(templateWorkflowStepActionAsDto);
       }
       
       public async Task<ServiceResult<List<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>>> GetTemplateWorkflowTransitionsAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowStepAction = (await templateWorkflowStepActionRepository.GetTemplateWorkflowTransitionsAsync()).Where(x => x is not null && rights.Step(x.Templateworkflowstepid));
           var templateWorkflowStepActionAsDto = templateWorkflowStepAction.Select(x => x!.ToTemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto()).ToList();
           return ServiceResult<List<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>>.Success(templateWorkflowStepActionAsDto);
       }

    }
}