using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IPermissionRepository : IGenericRepository<Permission>
    {
        /// <summary>Every rule with its assignment's rows, tracked (a change to one is saved; one row is one object).</summary>
        Task<List<Permission>> GetRulesAsync();
    }
}
