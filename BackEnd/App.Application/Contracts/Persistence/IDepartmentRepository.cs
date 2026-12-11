using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IDepartmentRepository : IGenericRepository<Department>
    {
        Task<Department?> GetUserAsync(Guid? id);
        Task<List<Department?>> GetUserAsync();
        Task<Department?> GetInverseParentDepartmentNavigationAsync(Guid? id);
        Task<List<Department?>> GetInverseParentDepartmentNavigationAsync();
        Task<Department?> GetParentDepartmentIdNavigationAsync(Guid? id);
        Task<List<Department?>> GetParentDepartmentIdNavigationAsync();
        Task<Department?> GetPositionsAsync(Guid? id);
        Task<List<Department?>> GetPositionsAsync();
    }
}
