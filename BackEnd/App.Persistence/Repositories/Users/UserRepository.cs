using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.Users
{
    public class UserRepository(AppDbContext context) : GenericRepository<User>(context), IUserRepository
    {
        public Task<User?> GetDepartmentsAsync(Guid? id)
        {
            return context.Users
                .Include(x => x.Departments)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<User?>> GetDepartmentsAsync()
        {
            return context.Users
                .Include(x => x.Departments)
                .AsQueryable()
                .ToList();
        }

        public Task<User?> GetPositionAsync(Guid? id)
        {
            return context.Users
                .Include(x => x.Position)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<User?>> GetPositionAsync()
        {
            return context.Users
                .Include(x => x.Position)
                .AsQueryable()
                .ToList();
        }

        public Task SetAvailabilityAsync(Guid userId, App.Domain.Enums.Availability? availability) =>
            context.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(set => set.SetProperty(u => u.Availability, availability));

        public Task<Dictionary<Guid, Guid>> PhotosAsync() =>
            context.Users.Where(u => !u.Isdeleted && u.Photofileid != null)
                .ToDictionaryAsync(u => u.Id, u => u.Photofileid!.Value);

        public Task<bool> IsPhotoAsync(Guid fileId) =>
            context.Users.AnyAsync(u => !u.Isdeleted && u.Photofileid == fileId);

    }
}
