using App.Application.Features.Caching;
using App.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace App.Persistence.Interceptors
{
    /// <summary>
    /// Tells the read caches (IDataChanges) which areas a save changed (performance review, 2026-10-29): the organization
    /// (people, positions, departments) and the running work (processes, steps, actions, and the designs and lists that
    /// decide who acts). Told when the save is done - the saving request reads its own changes - and again when its
    /// transaction commits or rolls back, so no copy read in between outlives it.
    /// </summary>
    public sealed class DataChangeInterceptor(IDataChanges changes) : SaveChangesInterceptor, IDbTransactionInterceptor
    {
        private readonly HashSet<DataArea> saving = [];
        private readonly HashSet<DataArea> inTransaction = [];

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Collect(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Collect(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            Tell(eventData.Context);
            return base.SavedChanges(eventData, result);
        }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            Tell(eventData.Context);
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override void SaveChangesFailed(DbContextErrorEventData eventData)
        {
            saving.Clear();
            base.SaveChangesFailed(eventData);
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            saving.Clear();
            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Ended();

        public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Ended();
            return Task.CompletedTask;
        }

        public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => Ended();

        public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Ended();
            return Task.CompletedTask;
        }

        private void Collect(DbContext? context)
        {
            if (context is null)
                return;
            foreach (var entry in context.ChangeTracker.Entries())
                if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && AreaOf(entry.Entity) is { } area)
                    saving.Add(area);
        }

        private void Tell(DbContext? context)
        {
            var open = context?.Database.CurrentTransaction is not null;
            foreach (var area in saving)
            {
                changes.Changed(area);
                if (open)
                    inTransaction.Add(area);
            }
            saving.Clear();
        }

        private void Ended()
        {
            foreach (var area in inTransaction)
                changes.Changed(area);
            inTransaction.Clear();
        }

        private static DataArea? AreaOf(object entity) => entity switch
        {
            User or Position or Department => DataArea.Organization,
            WorkflowInstance or WorkflowStep or WorkflowStepAction or TemplateWorkflow or TemplateWorkflowStep or Assignment or Assignee
                => DataArea.Work,
            _ => null
        };
    }
}
