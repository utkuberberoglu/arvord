using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IDelegationRepository : IGenericRepository<Delegation>
    {
        /// <summary>The delegations not removed, with their delegates' rows (read only).</summary>
        Task<List<Delegation>> GetActiveAsync();
    }
}
