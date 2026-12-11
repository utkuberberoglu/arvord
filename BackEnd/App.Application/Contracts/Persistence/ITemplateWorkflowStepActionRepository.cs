using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface ITemplateWorkflowStepActionRepository : IGenericRepository<TemplateWorkflowStepAction>
    {
        Task<TemplateWorkflowStepAction?> GetTemplateWorkflowStepAsync(Guid? id);
        Task<List<TemplateWorkflowStepAction?>> GetTemplateWorkflowStepAsync();
        Task<TemplateWorkflowStepAction?> GetTemplateWorkflowTransitionsAsync(Guid? id);
        Task<List<TemplateWorkflowStepAction?>> GetTemplateWorkflowTransitionsAsync();
    }
}
