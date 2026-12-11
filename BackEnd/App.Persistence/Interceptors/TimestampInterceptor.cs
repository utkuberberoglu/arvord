using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace App.Persistence.Interceptors
{
    /// <summary>
    /// Keeps the rows' own times (user decision 2026-10-12): a row that can change says in its own table when it last
    /// did (UpdatedAt), whatever else records it. The one place for it - on every save an entity that has an Updatedat
    /// and was changed gets it set, and a new one whose Createdat was not given gets that. Services do not set them.
    /// </summary>
    public sealed class TimestampInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Stamp(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Stamp(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private static void Stamp(DbContext? context)
        {
            if (context is null)
                return;
            var now = DateTime.UtcNow;
            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (entry.State == EntityState.Modified && entry.Metadata.FindProperty("Updatedat") is not null)
                    entry.Property("Updatedat").CurrentValue = now;
                else if (entry.State == EntityState.Added && entry.Metadata.FindProperty("Createdat") is { } created
                         && created.ClrType == typeof(DateTime) && (DateTime)entry.Property("Createdat").CurrentValue! == default)
                    entry.Property("Createdat").CurrentValue = now;
            }
        }
    }
}
