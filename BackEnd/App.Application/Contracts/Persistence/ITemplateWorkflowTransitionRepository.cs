using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface ITemplateWorkflowTransitionRepository : IGenericRepository<TemplateWorkflowTransition>
    {
        Task<TemplateWorkflowTransition?> GetTemplateWorkflowStepActionAsync(Guid? id);
        Task<List<TemplateWorkflowTransition?>> GetTemplateWorkflowStepActionAsync();
        Task<TemplateWorkflowTransition?> GetFromStepAsync(Guid? id);
        Task<List<TemplateWorkflowTransition?>> GetFromStepAsync();
        Task<TemplateWorkflowTransition?> GetToStepAsync(Guid? id);
        Task<List<TemplateWorkflowTransition?>> GetToStepAsync();

        /// <summary>All transitions of a template (by their source step), with the triggering action loaded.</summary>
        Task<List<TemplateWorkflowTransition>> GetByTemplateAsync(Guid templateWorkflowId);
    }
}
