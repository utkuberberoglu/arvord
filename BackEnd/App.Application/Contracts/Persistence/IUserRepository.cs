using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    public interface IUserRepository : IGenericRepository<User>
    {
        Task<User?> GetDepartmentsAsync(Guid? id);
        Task<List<User?>> GetDepartmentsAsync();
        Task<User?> GetPositionAsync(Guid? id);
        Task<List<User?>> GetPositionAsync();
        /// <summary>The person's own status, written straight to the row: not an administration change (no audit entry, no UpdatedAt).</summary>
        Task SetAvailabilityAsync(Guid userId, App.Domain.Enums.Availability? availability);

        /// <summary>Everyone's picture (not deleted, with one): person -> file.</summary>
        Task<Dictionary<Guid, Guid>> PhotosAsync();

        /// <summary>Whether this file is someone's picture now (a picture's link serves nothing else).</summary>
        Task<bool> IsPhotoAsync(Guid fileId);
    }
}
