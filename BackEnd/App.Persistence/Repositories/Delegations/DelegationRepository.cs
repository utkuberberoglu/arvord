using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.Delegations
{
    public class DelegationRepository(AppDbContext context) : GenericRepository<Delegation>(context), IDelegationRepository
    {
        public Task<List<Delegation>> GetActiveAsync() =>
            context.Delegations.AsNoTracking().Include(d => d.Assignment).ThenInclude(a => a!.Assignees).Where(d => !d.Isdeleted).ToListAsync();
    }
}
