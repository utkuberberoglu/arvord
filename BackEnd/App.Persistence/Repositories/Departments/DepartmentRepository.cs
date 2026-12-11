using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.Departments
{
    public class DepartmentRepository(AppDbContext context) : GenericRepository<Department>(context), IDepartmentRepository
    {

        public Task<Department?> GetUserAsync(Guid? id)
        {
            return context.Departments
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Department?>> GetUserAsync()
        {
            return context.Departments
                .Include(x => x.User)
                .AsQueryable()
                .ToList();
        }
        public Task<Department?> GetInverseParentDepartmentNavigationAsync(Guid? id)
        {
            return context.Departments
                .Include(x => x.InverseParentDepartmentNavigation)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Department?>> GetInverseParentDepartmentNavigationAsync()
        {
            return context.Departments
                .Include(x => x.InverseParentDepartmentNavigation)
                .AsQueryable()
                .ToList();
        }
        public Task<Department?> GetParentDepartmentIdNavigationAsync(Guid? id)
        {
            return context.Departments
                .Include(x => x.ParentDepartmentIdNavigation)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Department?>> GetParentDepartmentIdNavigationAsync()
        {
            return context.Departments
                .Include(x => x.ParentDepartmentIdNavigation)
                .AsQueryable()
                .ToList();
        }
        public Task<Department?> GetPositionsAsync(Guid? id)
        {
            return context.Departments
                .Include(x => x.Positions)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<Department?>> GetPositionsAsync()
        {
            return context.Departments
                .Include(x => x.Positions)
                .AsQueryable()
                .ToList();
        }

    }
}
