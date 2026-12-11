using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.Positions
{
    public class PositionRepository(AppDbContext context) : GenericRepository<Position>(context), IPositionRepository
    {

        public Task<Position?> GetDepartmentAsync(Guid? id)
        {
            return context.Positions
                .Include(x => x.Department)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Position?>> GetDepartmentAsync()
        {
            return context.Positions
                .Include(x => x.Department)
                .AsQueryable()
                .ToList();
        }
        public Task<Position?> GetInverseManagerPositionNavigationAsync(Guid? id)
        {
            return context.Positions
                .Include(x => x.InverseManagerPositionNavigation)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Position?>> GetInverseManagerPositionNavigationAsync()
        {
            return context.Positions
                .Include(x => x.InverseManagerPositionNavigation)
                .AsQueryable()
                .ToList();
        }
        public Task<Position?> GetManagerPositionIdNavigationAsync(Guid? id)
        {
            return context.Positions
                .Include(x => x.ManagerPositionIdNavigation)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Position?>> GetManagerPositionIdNavigationAsync()
        {
            return context.Positions
                .Include(x => x.ManagerPositionIdNavigation)
                .AsQueryable()
                .ToList();
        }

        public Task<Position?> GetUsersAsync(Guid? id)
        {
            return context.Positions
                .Include(x => x.Users)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Position?>> GetUsersAsync()
        {
            return context.Positions
                .Include(x => x.Users)
                .AsQueryable()
                .ToList();
        }
    }
}
