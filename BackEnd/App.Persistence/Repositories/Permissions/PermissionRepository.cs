using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.Permissions
{
    public class PermissionRepository(AppDbContext context) : GenericRepository<Permission>(context), IPermissionRepository
    {
        public Task<List<Permission>> GetRulesAsync() =>
            context.Permissions.Include(p => p.Assignment).ThenInclude(a => a!.Assignees).ToListAsync();
    }
}
