using App.Application.Texts;
using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Application.Features.TemplateWorkflows;
using App.Application.Features.TemplateWorkflows.Create;
using App.Application.Features.TemplateWorkflows.Dto;
using App.Application.Features.TemplateWorkflows.Update;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.TemplateWorkflows
{
    // The scaffold endpoints of the design tables are the designers' (workflow.design; the controller's RequireDesign):
    // a list holds only the processes the caller may design.
    public class TemplateWorkflowService(ITemplateWorkflowRepository templateWorkflowRepository, IDesignAccess designAccess, IUnitOfWork unitOfWork,
        IProcessCatalog catalog, IProcessCodeWriter processCode) : ITemplateWorkflowService
    {

        public async Task<ServiceResult<List<TemplateWorkflowDto>>> GetAllListAsync()
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflow = (await templateWorkflowRepository.GetAllAsync()).Where(t => rights.Process(t.Id));
            var templateWorkflowAsDto = templateWorkflow.Select(x => x.ToTemplateWorkflowDto()).ToList();
            return ServiceResult<List<TemplateWorkflowDto>>.Success(templateWorkflowAsDto);
        }

        public async Task<ServiceResult<List<TemplateWorkflowDto>>> GetPageAllListAsync(int pageNumber, int pageSize)
        {
            var rights = await designAccess.RightsAsync();
            var templateWorkflow = (await templateWorkflowRepository.GetAllAsync()).Where(t => rights.Process(t.Id))
                .Skip((pageNumber - 1) * pageSize).Take(pageSize);
            var templateWorkflowAsDto = templateWorkflow.Select(x => x.ToTemplateWorkflowDto()).ToList();
            return ServiceResult<List<TemplateWorkflowDto>>.Success(templateWorkflowAsDto);
        }

        public async Task<ServiceResult<TemplateWorkflowDto>> GetByIdAsync(Guid? id)
        {
            var templateWorkflow = await templateWorkflowRepository.GetByIdAsync(id);
            if (templateWorkflow is null)
                return ServiceResult<TemplateWorkflowDto>.Fail("TemplateWorkflow not found", HttpStatusCode.NotFound);

            var templateWorkflowAsDto = templateWorkflow.ToTemplateWorkflowDto();
            return ServiceResult<TemplateWorkflowDto>.Success(templateWorkflowAsDto)!;
        }

        public async Task<ServiceResult<CreateTemplateWorkflowResponse>> CreateAsync(CreateTemplateWorkflowRequest request)
        {
            var templateWorkflow = request.ToTemplateWorkflow();
            await templateWorkflowRepository.AddAsync(templateWorkflow);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CreateTemplateWorkflowResponse>.SuccessAsCreated(new CreateTemplateWorkflowResponse(templateWorkflow.Id), $"api/templateworkflow/{{templateWorkflow.Id}}");
        }

        public async Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowRequest request)
        {
            var templateWorkflow = await templateWorkflowRepository.GetByIdAsync(id);
            if (templateWorkflow is null)
                return ServiceResult.Fail("TemplateWorkflow not found", HttpStatusCode.NotFound);

            request.ApplyTo(templateWorkflow);
            templateWorkflowRepository.Update(templateWorkflow);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }


        public async Task<ServiceResult> DeleteAsync(Guid? id)
        {
            var templateWorkflow = await templateWorkflowRepository.GetByIdAsync(id);
            if (templateWorkflow is null)
                return ServiceResult.Fail("TemplateWorkflow not found", HttpStatusCode.NotFound);
            // A process whose tables other processes use stays (2026-12-06): their code would break with it, so it is said first.
            if (catalog.Processes.FirstOrDefault(p => p.TemplateId == templateWorkflow.Id) is { } code
                && DataCatalog.UsersOf(code, catalog.Processes, processCode).Where(u => u.Value.Count > 0).ToList() is { Count: > 0 } used)
            {
                var names = (await templateWorkflowRepository.GetAllAsync()).ToDictionary(t => t.Id, t => t.Name);
                string Named(Guid user) => names.TryGetValue(user, out var name) ? name : catalog.Processes.FirstOrDefault(p => p.TemplateId == user)?.ClassName ?? user.ToString();
                return ServiceResult.Fail(Text.Of("templateWorkflows.tablesUsed", new
                {
                    name = templateWorkflow.Name,
                    uses = string.Join("; ", used.Select(u => Text.Of("templateWorkflows.tableUsedBy", new { table = u.Key, processes = string.Join(", ", u.Value.Select(Named).Distinct()) })))
                }));
            }

            templateWorkflowRepository.Delete(templateWorkflow);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }
       public async Task<ServiceResult<TemplateWorkflowWithTemplateWorkflowStepsDto>> GetTemplateWorkflowStepsAsync(Guid? Id)
       {
           var templateWorkflow = await templateWorkflowRepository.GetTemplateWorkflowStepsAsync(Id);
           if (templateWorkflow is null)
           {
               return ServiceResult<TemplateWorkflowWithTemplateWorkflowStepsDto>.Fail("TemplateWorkflow Can Found", HttpStatusCode.NotFound);
           }
           var templateWorkflowAsDto = templateWorkflow.ToTemplateWorkflowWithTemplateWorkflowStepsDto();
           return ServiceResult<TemplateWorkflowWithTemplateWorkflowStepsDto>.Success(templateWorkflowAsDto);
       }

       public async Task<ServiceResult<List<TemplateWorkflowWithTemplateWorkflowStepsDto>>> GetTemplateWorkflowStepsAsync()
       {
           var rights = await designAccess.RightsAsync();
           var templateWorkflow = (await templateWorkflowRepository.GetTemplateWorkflowStepsAsync()).Where(x => x is not null && rights.Process(x.Id));
           var templateWorkflowAsDto = templateWorkflow.Select(x => x!.ToTemplateWorkflowWithTemplateWorkflowStepsDto()).ToList();
           return ServiceResult<List<TemplateWorkflowWithTemplateWorkflowStepsDto>>.Success(templateWorkflowAsDto);
       }

    }
}
