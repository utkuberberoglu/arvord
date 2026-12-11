using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Contracts.Persistence
{
    public interface IWorkflowInstanceRepository : IGenericRepository<WorkflowInstance>
    {

        /// <summary>
        /// At most take instances this person started, with their process, sorted in the database: the ones in first,
        /// then the running ones, then the ended ones (completed, cancelled); the newest first within each.
        /// </summary>
        Task<List<WorkflowInstance>> GetStartedByAsync(Guid userId, IReadOnlyCollection<Guid> first, int take);

        /// <summary>How many of the instances this person started run now, and how many completed since a moment.</summary>
        Task<(int Running, int CompletedSince)> CountStartedByAsync(Guid userId, DateTime since);

        /// <summary>
        /// One instance with what the flow view needs besides its design (IDesignVersions): the process,
        /// runtime steps with their actions and actors, and the initiator.
        /// </summary>
        Task<WorkflowInstance?> GetFlowAsync(Guid instanceId);

        /// <summary>One instance, tracked, with all its rows: the engine adds rows and saves once.</summary>
        Task<WorkflowInstance?> GetForEngineAsync(Guid instanceId);

        /// <summary>
        /// One instance with what the read rule needs (RequestAccess): its rows with their action (who acted);
        /// who can act on an open task now comes from the request's design (IDesignVersions).
        /// </summary>
        Task<WorkflowInstance?> GetReadersAsync(Guid instanceId);

        /// <summary>Running instances with their process, requester, rows and who acted on them (process lists), oldest first.</summary>
        Task<List<WorkflowInstance>> GetRunningAsync();

        /// <summary>
        /// The newest instances of these statuses, at most take, loaded like GetRunningAsync; of one process
        /// (templateId), started by one of these people (initiators), and/or with one of these participants (started
        /// it or acted on one of its steps) when given.
        /// </summary>
        Task<List<WorkflowInstance>> GetLatestAsync(IReadOnlyCollection<InstanceStatus> statuses, Guid? templateId, IReadOnlyCollection<Guid>? initiators, IReadOnlyCollection<Guid>? participants, int take);

        /// <summary>How many instances have this status, with the same filters as GetLatestAsync.</summary>
        int CountFinished(InstanceStatus status, Guid? templateId, IReadOnlyCollection<Guid>? initiators, IReadOnlyCollection<Guid>? participants);

        /// <summary>How many instances have this status, per process (one grouped count), with GetLatestAsync's participants.</summary>
        Task<Dictionary<Guid, int>> CountFinishedByProcessAsync(InstanceStatus status, IReadOnlyCollection<Guid>? participants);

        /// <summary>The instance with this request number (unique), or null.</summary>
        Task<Guid?> FindIdByNumberAsync(long requestNumber);
    }
}
