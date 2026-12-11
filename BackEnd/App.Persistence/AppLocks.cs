using App.Application.Contracts.Persistence;
using App.Persistence.Engines;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data.Common;

namespace App.Persistence
{
    /// <summary>
    /// The product's named locks, owned by the context's current transaction (the database's own kind: DatabaseEngine.LockSql).
    /// Every key is taken in one name space ("bpm:" + key), whoever asks.
    /// </summary>
    public sealed class AppLocks(AppDbContext db, DatabaseEngine engine) : IAppLocks
    {
        public async Task TakeAsync(string key)
        {
            await using var command = Command(db, engine, key);
            Check(key, await command.ExecuteScalarAsync());
        }

        /// <summary>The same lock for a caller that cannot wait asynchronously (the SDK's IProcessData.Lock).</summary>
        public static void Take(AppDbContext db, DatabaseEngine engine, string key)
        {
            using var command = Command(db, engine, key);
            Check(key, command.ExecuteScalar());
        }

        private static DbCommand Command(AppDbContext db, DatabaseEngine engine, string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Give the lock a key.", nameof(key));
            var transaction = db.Database.CurrentTransaction
                ?? throw new InvalidOperationException("A lock is held by a transaction; this call has none.");
            var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = engine.LockSql;
            var resource = command.CreateParameter();
            resource.ParameterName = "@p0";
            resource.Value = "bpm:" + key;
            command.Parameters.Add(resource);
            return command;
        }

        private static void Check(string key, object? result)
        {
            if (Convert.ToInt32(result) < 0)
                throw new InvalidOperationException($"The lock \"{key}\" could not be taken; try again.");
        }
    }
}
