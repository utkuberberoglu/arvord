using App.Application.Texts;
using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Application.Features.TemplateWorkflowTransitions;
using App.Application.Features.TemplateWorkflowTransitions.Create;
using App.Application.Features.TemplateWorkflowTransitions.Dto;
using App.Application.Features.TemplateWorkflowTransitions.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.TemplateWorkflowTransitions
{
    // The scaffold endpoints of the design tables are the designers' (workflow.design; the controller's RequireDesign for the
    // row in the address, here for the steps and the action a request names): a list holds only the paths of processes the
    // caller may design, and a path is deleted by the designer's own rules.
    public class TemplateWorkflowTransitionService(
        ITemplateWorkflowTransitionRepository templateWorkflowTransitionRepository,
        IDesignAccess designAccess,
        IDesignerService designerService,
        IUnitOfWork unitOfWork) : ITemplateWorkflowTransitionService
    {
       
        public async Task<ServiceResult<List<TemplateWorkflowTransitionDto>>> GetAllListAsync()
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflowTransition = (await templateWorkflowTransitionRepository.GetAllAsync()).Where(p => rights.Step(p.Fromstepid));
            var templateWorkflowTransitionAsDto = templateWorkflowTransition.Select(x => x.ToTemplateWorkflowTransitionDto()).ToList();
            return ServiceResult<List<TemplateWorkflowTransitionDto>>.Success(templateWorkflowTransitionAsDto);
        }

        public async Task<ServiceResult<List<TemplateWorkflowTransitionDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflowTransition = (await templateWorkflowTransitionRepository.GetAllAsync()).Where(p => rights.Step(p.Fromstepid))
                .Skip((pageNumber - 1) * pageSize).Take(pageSize);
            var templateWorkflowTransitionAsDto = templateWorkflowTransition.Select(x => x.ToTemplateWorkflowTransitionDto()).ToList();
            return ServiceResult<List<TemplateWorkflowTransitionDto>>.Success(templateWorkflowTransitionAsDto);
        }

        public async Task<ServiceResult<TemplateWorkflowTransitionDto>> GetByIdAsync(Guid? id)
        {
            var templateWorkflowTransition = await templateWorkflowTransitionRepository.GetByIdAsync(id);
            if (templateWorkflowTransition is null)
                return ServiceResult<TemplateWorkflowTransitionDto>.Fail("TemplateWorkflowTransition not found", HttpStatusCode.NotFound);

            var templateWorkflowTransitionAsDto = templateWorkflowTransition.ToTemplateWorkflowTransitionDto();
            return ServiceResult<TemplateWorkflowTransitionDto>.Success(templateWorkflowTransitionAsDto)!;
        }

        public async Task<ServiceResult<CreateTemplateWorkflowTransitionResponse>> CreateAsync(CreateTemplateWorkflowTransitionRequest request)
        {
            if (!await MayDesignAsync(request.FromStepId, request.ToStepId, request.TemplateWorkflowStepActionId))
                return ServiceResult<CreateTemplateWorkflowTransitionResponse>.Fail(DesignAccess.NotAllowed, HttpStatusCode.Forbidden);
            var templateWorkflowTransition = request.ToTemplateWorkflowTransition();
            // Said before the database's check (CK_TplWfTransitions_NoAutoLoop) would refuse it.
            if (templateWorkflowTransition.LoopsForEver())
                return ServiceResult<CreateTemplateWorkflowTransitionResponse>.Fail(AutomaticLoop);
            await templateWorkflowTransitionRepository.AddAsync(templateWorkflowTransition);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreateTemplateWorkflowTransitionResponse>.SuccessAsCreated(new CreateTemplateWorkflowTransitionResponse(templateWorkflowTransition.Id), $"api/templateworkflowtransition/{{templateWorkflowTransition.Id}}");
        }

        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowTransitionRequest request)
        {
            var templateWorkflowTransition = await templateWorkflowTransitionRepository.GetByIdAsync(id);
            if (templateWorkflowTransition is null)
                return ServiceResult.Fail("TemplateWorkflowTransition not found", HttpStatusCode.NotFound);
            if (!await MayDesignAsync(request.FromStepId, request.ToStepId, request.TemplateWorkflowStepActionId))
                return ServiceResult.Fail(DesignAccess.NotAllowed, HttpStatusCode.Forbidden);

            request.ApplyTo(templateWorkflowTransition);
            templateWorkflowTransitionRepository.Update(templateWorkflowTransition);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }


        // As the designer deletes it: not one processes have used or a saved version has.
        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            if (id is not Guid transitionId)
                return ServiceResult.Fail("TemplateWorkflowTransition not found", HttpStatusCode.NotFound);
            return ServiceResult.Of(await designerService.DeletePathAsync(transitionId));
        }

        /// <summary>An automatic path back to the step it leaves (TemplateWorkflowTransition.LoopsForEver); one an action takes may.</summary>
        public static string AutomaticLoop => Text.Of("templateWorkflows.automaticLoop");

        // The steps a path joins and its action (none: automatic) must all be of processes the caller may design.
        private async Task<bool> MayDesignAsync(Guid fromStepId, Guid toStepId, Guid? actionId) =>
            await designAccess.CanDesignAsync(DesignTarget.Step, fromStepId)
            && await designAccess.CanDesignAsync(DesignTarget.Step, toStepId)
            && (actionId is not Guid action || await designAccess.CanDesignAsync(DesignTarget.Action, action));
       public async Task<ServiceResult<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>> GetTemplateWorkflowStepActionAsync(Guid? Id)
       {
           var templateWorkflowTransition = await templateWorkflowTransitionRepository.GetTemplateWorkflowStepActionAsync(Id);
           if (templateWorkflowTransition is null)
           {
               return ServiceResult<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>.Fail("TemplateWorkflowTransition Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowTransitionAsDto = templateWorkflowTransition.ToTemplateWorkflowTransitionWithTemplateWorkflowStepActionDto();
           return ServiceResult<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>.Success(templateWorkflowTransitionAsDto);
       }
       
       public async Task<ServiceResult<List<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>>> GetTemplateWorkflowStepActionAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowTransition = (await templateWorkflowTransitionRepository.GetTemplateWorkflowStepActionAsync()).Where(x => x is not null && rights.Step(x.Fromstepid));
           var templateWorkflowTransitionAsDto = templateWorkflowTransition.Select(x => x!.ToTemplateWorkflowTransitionWithTemplateWorkflowStepActionDto()).ToList();
           return ServiceResult<List<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>>.Success(templateWorkflowTransitionAsDto);
       }
       public async Task<ServiceResult<TemplateWorkflowTransitionWithFromStepDto>> GetFromStepAsync(Guid? Id)
       {
           var templateWorkflowTransition = await templateWorkflowTransitionRepository.GetFromStepAsync(Id);
           if (templateWorkflowTransition is null)
           {
               return ServiceResult<TemplateWorkflowTransitionWithFromStepDto>.Fail("TemplateWorkflowTransition Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowTransitionAsDto = templateWorkflowTransition.ToTemplateWorkflowTransitionWithFromStepDto();
           return ServiceResult<TemplateWorkflowTransitionWithFromStepDto>.Success(templateWorkflowTransitionAsDto);
       }
       
       public async Task<ServiceResult<List<TemplateWorkflowTransitionWithFromStepDto>>> GetFromStepAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowTransition = (await templateWorkflowTransitionRepository.GetFromStepAsync()).Where(x => x is not null && rights.Step(x.Fromstepid));
           var templateWorkflowTransitionAsDto = templateWorkflowTransition.Select(x => x!.ToTemplateWorkflowTransitionWithFromStepDto()).ToList();
           return ServiceResult<List<TemplateWorkflowTransitionWithFromStepDto>>.Success(templateWorkflowTransitionAsDto);
       }
       public async Task<ServiceResult<TemplateWorkflowTransitionWithToStepDto>> GetToStepAsync(Guid? Id)
       {
           var templateWorkflowTransition = await templateWorkflowTransitionRepository.GetToStepAsync(Id);
           if (templateWorkflowTransition is null)
           {
               return ServiceResult<TemplateWorkflowTransitionWithToStepDto>.Fail("TemplateWorkflowTransition Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowTransitionAsDto = templateWorkflowTransition.ToTemplateWorkflowTransitionWithToStepDto();
           return ServiceResult<TemplateWorkflowTransitionWithToStepDto>.Success(templateWorkflowTransitionAsDto);
       }
       
       public async Task<ServiceResult<List<TemplateWorkflowTransitionWithToStepDto>>> GetToStepAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflowTransition = (await templateWorkflowTransitionRepository.GetToStepAsync()).Where(x => x is not null && rights.Step(x.Fromstepid));
           var templateWorkflowTransitionAsDto = templateWorkflowTransition.Select(x => x!.ToTemplateWorkflowTransitionWithToStepDto()).ToList();
           return ServiceResult<List<TemplateWorkflowTransitionWithToStepDto>>.Success(templateWorkflowTransitionAsDto);
       }

    }
}