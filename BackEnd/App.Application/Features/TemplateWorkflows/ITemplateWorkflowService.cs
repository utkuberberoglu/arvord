using App.Application.Features.TemplateWorkflows.Create;
using App.Application.Features.TemplateWorkflows.Dto;
using App.Application.Features.TemplateWorkflows.Update;
namespace App.Application.Features.TemplateWorkflows
{
    public interface ITemplateWorkflowService
    {
        Task<ServiceResult<TemplateWorkflowDto?>> GetByIdAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowDto>>> GetAllListAsync();
        Task<ServiceResult<List<TemplateWorkflowDto>>> GetPageAllListAsync(int pageNumber, int pageSize);
        Task<ServiceResult<CreateTemplateWorkflowResponse>> CreateAsync(CreateTemplateWorkflowRequest request);
        Task<ServiceResult> UpdateAsync(Guid? id, UpdateTemplateWorkflowRequest request);
        Task<ServiceResult> DeleteAsync(Guid? id);
        Task<ServiceResult<TemplateWorkflowWithTemplateWorkflowStepsDto>> GetTemplateWorkflowStepsAsync(Guid? Id);
        Task<ServiceResult<List<TemplateWorkflowWithTemplateWorkflowStepsDto>>> GetTemplateWorkflowStepsAsync();
    }
}