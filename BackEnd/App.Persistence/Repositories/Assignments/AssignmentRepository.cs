using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Repositories.Assignments
{
    public class AssignmentRepository(AppDbContext context) : GenericRepository<Assignment>(context), IAssignmentRepository
    {
        public async Task<Assignment?> GetListAsync(Guid? id) =>
            id is Guid listId ? await context.Assignments.Include(a => a.Assignees).FirstOrDefaultAsync(a => a.Id == listId) : null;
    }
}
