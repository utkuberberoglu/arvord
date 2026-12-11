using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IAssignmentRepository : IGenericRepository<Assignment>
    {
        /// <summary>One list with its rows, tracked (a change to it is saved); null when there is none.</summary>
        Task<Assignment?> GetListAsync(Guid? id);
    }
}
