using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflowSteps.Update;
namespace App.Application.Features.TemplateWorkflowSteps
{
    public interface ITemplateWorkflowStepService
    {
        Task<ServiceResult<TemplateWorkflowStepDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepDto>>> GetAllListAsync();
        Task<ServiceResult<List<TemplateWorkflowStepDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreateTemplateWorkflowStepResponse>> CreateAsync(CreateTemplateWorkflowStepRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowStepRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>> GetTemplateWorkflowStepActionsAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowStepActionsDto>>> GetTemplateWorkflowStepActionsAsync();
        Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowDto>> GetTemplateWorkflowAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowDto>>> GetTemplateWorkflowAsync();
        Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>> GetTemplateWorkflowTransitionFromStepsAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto>>> GetTemplateWorkflowTransitionFromStepsAsync();
        Task<ServiceResult<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>> GetTemplateWorkflowTransitionToStepsAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto>>> GetTemplateWorkflowTransitionToStepsAsync();
    }
}