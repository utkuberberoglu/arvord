using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface ITemplateWorkflowStepRepository : IGenericRepository<TemplateWorkflowStep>
    {
        /// <summary>A step with its assignees, tracked (the designer replaces them).</summary>
        Task<TemplateWorkflowStep?> GetWithAssigneesAsync(Guid id);
        Task<TemplateWorkflowStep?> GetTemplateWorkflowStepActionsAsync(Guid? id);
        Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowStepActionsAsync();
        Task<TemplateWorkflowStep?> GetTemplateWorkflowAsync(Guid? id);
        Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowAsync();
        Task<TemplateWorkflowStep?> GetTemplateWorkflowTransitionFromStepsAsync(Guid? id);
        Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowTransitionFromStepsAsync();
        Task<TemplateWorkflowStep?> GetTemplateWorkflowTransitionToStepsAsync(Guid? id);
        Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowTransitionToStepsAsync();
    }
}
