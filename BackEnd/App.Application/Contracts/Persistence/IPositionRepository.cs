using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IPositionRepository : IGenericRepository<Position>
    {
        Task<Position?> GetDepartmentAsync(Guid? id);
        Task<List<Position?>> GetDepartmentAsync();
        Task<Position?> GetInverseManagerPositionNavigationAsync(Guid? id);
        Task<List<Position?>> GetInverseManagerPositionNavigationAsync();
        Task<Position?> GetManagerPositionIdNavigationAsync(Guid? id);
        Task<List<Position?>> GetManagerPositionIdNavigationAsync();
        Task<Position?> GetUsersAsync(Guid? id);
        Task<List<Position?>> GetUsersAsync();
    }
}
