using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface ITemplateWorkflowRepository : IGenericRepository<TemplateWorkflow>
    {
        Task<TemplateWorkflow?> GetTemplateWorkflowStepsAsync(Guid? id);
        Task<List<TemplateWorkflow?>> GetTemplateWorkflowStepsAsync();

        /// <summary>
        /// A template's whole design, read-only: steps with their actions, field rules and outgoing
        /// paths, and the form fields (deleted ones too: old values stay readable).
        /// </summary>
        Task<TemplateWorkflow?> GetDesignAsync(Guid templateId);

        /// <summary>The start steps of these processes (the ones in use) with their assignment - who may start them - in one read.</summary>
        Task<List<TemplateWorkflowStep>> GetStartStepsAsync(IReadOnlyCollection<Guid> templateIds);
    }
}
