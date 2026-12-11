using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IProjectTicketRepository : IGenericRepository<ProjectTicket>
    {
        /// <summary>
        /// Gives every ticket of the project a rank again, in their present order, a step apart. Only the rank column
        /// is written (no other value of a ticket is touched). Used when two neighbours have no room left between them.
        /// </summary>
        Task RenumberAsync(Guid projectId, long step);
    }
}
