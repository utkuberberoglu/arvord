using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Application.Features.TemplateWorkflowSteps;
using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflowSteps.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.TemplateWorkflowSteps
{
    // The scaffold endpoints of the design tables are the designers' (workflow.design; the controller's RequireDesign for the
    // row in the address, here for the process a request names): a list holds only the steps of processes the caller may
    // design, and a step is deleted by the designer's own rules.
    public class TemplateWorkflowStepService(
        ITemplateWorkflowStepRepository templateWorkflowStepRepository,
        IDesignAccess designAccess,
        IDesignerService designerService,
        IUnitOfWork unitOfWork) : ITemplateWorkflowStepService
    {

        public async Task<ServiceResult<List<TemplateWorkflowStepDto>>> GetAllListAsync()
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflowStep = (await templateWorkflowStepRepository.GetAllAsync()).Where(s => rights.Process(s.Templateworkflowid));
            var templateWorkflowStepAsDto = templateWorkflowStep.Select(x => x.ToTemplateWorkflowStepDto()).ToList();
            return ServiceResult<List<TemplateWorkflowStepDto>>.Success(templateWorkflowStepAsDto);
        }

        public async Task<ServiceResult<List<TemplateWorkflowStepDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflowStep = (await templateWorkflowStepRepository.GetAllAsync()).Where(s => rights.Process(s.Templateworkflowid))
                .Skip((pageNumber - 1) * pageSize).Take(pageSize);
            var templateWorkflowStepAsDto = templateWorkflowStep.Select(x => x.ToTemplateWorkflowStepDto()).ToList();
            return ServiceResult<List<TemplateWorkflowStepDto>>.Success(templateWorkflowStepAsDto);
        }

        public async Task<ServiceResult<TemplateWorkflowStepDto>> GetByIdAsync(Guid? id)
        {
            var templateWorkflowStep = await templateWorkflowStepRepository.GetByIdAsync(id);
            if (templateWorkflowStep is null)
                return ServiceResult<TemplateWorkflowStepDto>.Fail("TemplateWorkflowStep not found", HttpStatusCode.NotFound);

            var templateWorkflowStepAsDto = templateWorkflowStep.ToTemplateWorkflowStepDto();
            return ServiceResult<TemplateWorkflowStepDto>.Success(templateWorkflowStepAsDto)!;
        }

        public async Task<ServiceResult<CreateTemplateWorkflowStepResponse>> CreateAsync(CreateTemplateWorkflowStepRequest request)
        {
            if (!await designAccess.CanDesignAsync(DesignTarget.Process, request.TemplateWorkflowId))
                return ServiceResult<CreateTemplateWorkflowStepResponse>.Fail(DesignAccess.NotAllowed, HttpStatusCode.Forbidden);
            var templateWorkflowStep = request.ToTemplateWorkflowStep();
            await templateWorkflowStepRepository.AddAsync(templateWorkflowStep);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreateTemplateWorkflowStepResponse>.SuccessAsCreated(new CreateTemplateWorkflowStepResponse(templateWorkflowStep.Id), $"api/templateworkflowstep/{{templateWorkflowStep.Id}}");
        }

        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowStepRequest request)
        {
            var templateWorkflowStep = await templateWorkflowStepRepository.GetByIdAsync(id);
            if (templateWorkflowStep is null)
                return ServiceResult.Fail("TemplateWorkflowStep not found", HttpStatusCode.NotFound);
            // The process it belongs to afterwards must be one the caller may design too.
            if (!await designAccess.CanDesignAsync(DesignTarget.Process, request.TemplateWorkflowId))
                return ServiceResult.Fail(DesignAccess.NotAllowed, HttpStatusCode.Forbidden);

            request.ApplyTo(templateWorkflowStep);
            templateWorkflowStepRepository.Update(templateWorkflowStep);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }


        // As the designer deletes it: not the start, not one processes have passed through or a saved version has.
        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            if (id is not Guid stepId)
                return ServiceResult.Fail("TemplateWorkflowStep not found", HttpStatusCode.NotFound);
            return ServiceResult.Of(await designerService.DeleteStepAsync(stepId));
        }
       public async Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>> GetTemplateWorkflowStepActionsAsync(Guid? Id)
       {
           var templateWorkflowStep = await templateWorkflowStepRepository.GetTemplateWorkflowStepActionsAsync(Id);
           if (templateWorkflowStep is null)
           {
               return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>.Fail("TemplateWorkflowStep Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowStepAsDto = templateWorkflowStep.ToTemplateWorkflowStepWithTemplateWorkflowStepActionsDto();
           return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>.Success(templateWorkflowStepAsDto);
       }

       public async Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>>> GetTemplateWorkflowStepActionsAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowStep = (await templateWorkflowStepRepository.GetTemplateWorkflowStepActionsAsync()).Where(x => x is not null && rights.Process(x.Templateworkflowid));
           var templateWorkflowStepAsDto = templateWorkflowStep.Select(x => x!.ToTemplateWorkflowStepWithTemplateWorkflowStepActionsDto()).ToList();
           return ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>>.Success(templateWorkflowStepAsDto);
       }

       public async Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowDto>> GetTemplateWorkflowAsync(Guid? Id)
       {
           var templateWorkflowStep = await templateWorkflowStepRepository.GetTemplateWorkflowAsync(Id);
           if (templateWorkflowStep is null)
           {
               return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowDto>.Fail("TemplateWorkflowStep Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowStepAsDto = templateWorkflowStep.ToTemplateWorkflowStepWithTemplateWorkflowDto();
           return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowDto>.Success(templateWorkflowStepAsDto);
       }

       public async Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowDto>>> GetTemplateWorkflowAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowStep = (await templateWorkflowStepRepository.GetTemplateWorkflowAsync()).Where(x => x is not null && rights.Process(x.Templateworkflowid));
           var templateWorkflowStepAsDto = templateWorkflowStep.Select(x => x!.ToTemplateWorkflowStepWithTemplateWorkflowDto()).ToList();
           return ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowDto>>.Success(templateWorkflowStepAsDto);
       }
       public async Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>> GetTemplateWorkflowTransitionFromStepsAsync(Guid? Id)
       {
           var templateWorkflowStep = await templateWorkflowStepRepository.GetTemplateWorkflowTransitionFromStepsAsync(Id);
           if (templateWorkflowStep is null)
           {
               return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>.Fail("TemplateWorkflowStep Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowStepAsDto = templateWorkflowStep.ToTemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto();
           return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>.Success(templateWorkflowStepAsDto);
       }

       public async Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>>> GetTemplateWorkflowTransitionFromStepsAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowStep = (await templateWorkflowStepRepository.GetTemplateWorkflowTransitionFromStepsAsync()).Where(x => x is not null && rights.Process(x.Templateworkflowid));
           var templateWorkflowStepAsDto = templateWorkflowStep.Select(x => x!.ToTemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto()).ToList();
           return ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>>.Success(templateWorkflowStepAsDto);
       }
       public async Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>> GetTemplateWorkflowTransitionToStepsAsync(Guid? Id)
       {
           var templateWorkflowStep = await templateWorkflowStepRepository.GetTemplateWorkflowTransitionToStepsAsync(Id);
           if (templateWorkflowStep is null)
           {
               return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>.Fail("TemplateWorkflowStep Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowStepAsDto = templateWorkflowStep.ToTemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto();
           return ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>.Success(templateWorkflowStepAsDto);
       }

       public async Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>>> GetTemplateWorkflowTransitionToStepsAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowStep = (await templateWorkflowStepRepository.GetTemplateWorkflowTransitionToStepsAsync()).Where(x => x is not null && rights.Process(x.Templateworkflowid));
           var templateWorkflowStepAsDto = templateWorkflowStep.Select(x => x!.ToTemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto()).ToList();
           return ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>>.Success(templateWorkflowStepAsDto);
       }

    }
}
