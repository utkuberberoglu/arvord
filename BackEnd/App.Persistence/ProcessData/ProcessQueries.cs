using App.Application.Features.Processes;
using App.Persistence.Engines;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Data.Common;

namespace App.Persistence.ProcessData
{
    /// <summary>
    /// The process data of one request as process code reads it (SDK 1.17): the models' tables (process.DataModels, read
    /// once) and one EF context (ProcessDataContext) for the models and the product tables (ProductTables), so a query joins
    /// them. It runs on the product's own connection, in its transaction when there is one, so a call reads back what it wrote.
    /// </summary>
    public sealed class ProcessQueries(AppDbContext db, DatabaseEngine engine, IProcessCatalog catalog, ILogger<ProcessQueries> logger) : IDisposable
    {
        private Dictionary<Guid, string>? tables;   // model GUID -> its table
        private ProcessDataContext? context;
        private Exception? broken;

        /// <summary>The models process code reads and writes now: the shared modules' and the processes', each without problems.</summary>
        public IReadOnlyList<DataModelInfo> Models =>
            catalog.Modules.Where(m => m.Problems.Count == 0).SelectMany(m => m.DataModels)
                .Concat(catalog.Processes.Where(p => p.Problems.Count == 0).SelectMany(p => p.DataModels))
                .ToList();

        /// <summary>The process whose code declares a model class (by its full name), whatever its problems: whose table a call cannot use now.</summary>
        public CompiledProcess? OwnerOf(Type model) =>
            catalog.Processes.FirstOrDefault(p => p.DataModels.Any(m => m.Type.FullName == model.FullName));

        /// <summary>The table of a model (the one its GUID owns, kept when the class is renamed); refused while it is not made.</summary>
        public string TableOf(DataModelInfo model) =>
            TableOrNull(model) ?? throw new InvalidOperationException($"The table of {model.Type.Name} is not made yet; restart the API so it is created.");

        public string? TableOrNull(DataModelInfo model) => Registry().TryGetValue(model.ModelId, out var table) ? table : null;

        /// <summary>A model's rows as an EF query: navigations in it, Include, joins with the other models and the product tables.</summary>
        public IQueryable<T> Rows<T>(DataModelInfo model) where T : class
        {
            TableOf(model);
            var models = Context() ?? throw new InvalidOperationException($"Process data cannot be read now: {broken!.Message}");
            return models.Set<T>().AsNoTracking();
        }

        /// <summary>
        /// Where the product tables are read: the models' context, so one query joins both; the product's own context when the
        /// models cannot be mapped (a fault of the core, logged) - the product tables still read.
        /// </summary>
        public DbContext ProductContext => (DbContext?)Context() ?? db;

        public void Dispose() => context?.Dispose();

        // Made on first use and kept for the request; EF keeps the mapped model itself, one per set of models (ProcessModelMap.Key).
        private ProcessDataContext? Context()
        {
            if (context is not null || broken is not null)
                return context;
            ProcessDataContext? made = null;
            try
            {
                var models = Models.GroupBy(m => m.Type).Select(g => g.First()).Select(m => (m, TableOrNull(m) ?? m.Table)).ToList();
                var options = new DbContextOptionsBuilder<ProcessDataContext>();
                engine.UseConnection(options, db.Database.GetDbConnection());
                options.ReplaceService<IModelCacheKeyFactory, ProcessModelCacheKey>()
                    .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
                    .AddInterceptors(new SharedTransaction(db));
                made = new ProcessDataContext(options.Options, new ProcessModelMap(models, engine.Name), engine);
                _ = made.Model; // a mapping EF refuses is found here, not in the first query
                context = made;
            }
            catch (Exception exception)
            {
                made?.Dispose();
                broken = exception;
                logger.LogError(exception, "The process data models could not be mapped; process code cannot read them until the code or the core is fixed.");
            }
            return context;
        }

        private Dictionary<Guid, string> Registry()
        {
            if (tables is null)
            {
                var read = new Dictionary<Guid, string>();
                var connection = db.Database.GetDbConnection();
                if (connection.State != ConnectionState.Open)
                    db.Database.OpenConnection(); // EF keeps it open for the request and closes it on dispose
                using var command = connection.CreateCommand();
                command.CommandText = ProcessDataStore.RegistrySql;
                command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    read[reader.GetGuid(0)] = reader.GetString(1);
                tables = read;
            }
            return tables;
        }

        // Every command of the models' context runs in the product context's transaction, the one there is at that moment: a call
        // reads back what it wrote (ProcessDataStore writes on the product's context), and never waits on its own locks.
        private sealed class SharedTransaction(AppDbContext db) : DbCommandInterceptor
        {
            public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
            {
                Join(command);
                return result;
            }

            public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
                InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
            {
                Join(command);
                return ValueTask.FromResult(result);
            }

            public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
            {
                Join(command);
                return result;
            }

            public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData,
                InterceptionResult<object> result, CancellationToken cancellationToken = default)
            {
                Join(command);
                return ValueTask.FromResult(result);
            }

            private void Join(DbCommand command) => command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        }
    }
}
