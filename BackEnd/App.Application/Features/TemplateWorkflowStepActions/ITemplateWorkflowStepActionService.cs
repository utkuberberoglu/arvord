using App.Application.Features.TemplateWorkflowStepActions.Create;
using App.Application.Features.TemplateWorkflowStepActions.Dto;
using App.Application.Features.TemplateWorkflowStepActions.Update;
namespace App.Application.Features.TemplateWorkflowStepActions
{
    public interface ITemplateWorkflowStepActionService
    {
        Task<ServiceResult<TemplateWorkflowStepActionDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepActionDto>>> GetAllListAsync();
        Task<ServiceResult<List<TemplateWorkflowStepActionDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreateTemplateWorkflowStepActionResponse>> CreateAsync(CreateTemplateWorkflowStepActionRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowStepActionRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>> GetTemplateWorkflowStepAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepActionWithTemplateWorkflowStepDto>>> GetTemplateWorkflowStepAsync();
        Task<ServiceResult<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>> GetTemplateWorkflowTransitionsAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto>>> GetTemplateWorkflowTransitionsAsync();
    }
}