using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IWorkflowStepRepository : IGenericRepository<WorkflowStep>
    {

        /// <summary>
        /// Every open task (a Task row without an action) in a running instance, with its
        /// template step and instance. Who may act on each is decided by IAssigneeResolver, not by
        /// this query. Ordered by due date, then creation.
        /// </summary>
        Task<List<WorkflowStep>> GetOpenStepsAsync();

        /// <summary>One row, read-only, with its template step (and template), the action taken and the instance.</summary>
        Task<WorkflowStep?> GetTaskAsync(Guid stepId);
    }
}
