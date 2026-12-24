using App.Application.Contracts.Persistence;
using App.Repositories;

namespace App.Persistence
{
    public class UnitOfWork(AppDbContext context) : IUnitOfWork
    {
        public bool InTransaction => context.Database.CurrentTransaction is not null;

        public void Discard() => context.ChangeTracker.Clear();

        public async Task<int> SaveChangesAsync()
        {
            try
            {
                return await context.SaveChangesAsync();
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException concurrency)
            {
                throw new ConcurrentChangeException(concurrency);
            }
        }
    }
}
