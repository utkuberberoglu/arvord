using App.Application.Features.TemplateWorkflowTransitions.Create;
using App.Application.Features.TemplateWorkflowTransitions.Dto;
using App.Application.Features.TemplateWorkflowTransitions.Update;
namespace App.Application.Features.TemplateWorkflowTransitions
{
    public interface ITemplateWorkflowTransitionService
    {
        Task<ServiceResult<TemplateWorkflowTransitionDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowTransitionDto>>> GetAllListAsync();
        Task<ServiceResult<List<TemplateWorkflowTransitionDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreateTemplateWorkflowTransitionResponse>> CreateAsync(CreateTemplateWorkflowTransitionRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowTransitionRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>> GetTemplateWorkflowStepActionAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto>>> GetTemplateWorkflowStepActionAsync();
        Task<ServiceResult<TemplateWorkflowTransitionWithFromStepDto>> GetFromStepAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowTransitionWithFromStepDto>>> GetFromStepAsync();
        Task<ServiceResult<TemplateWorkflowTransitionWithToStepDto>> GetToStepAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowTransitionWithToStepDto>>> GetToStepAsync();
    }
}