using App.Application.Features.Processes;
using App.Persistence.Engines;
using App.Repositories;
using App.Sdk;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Collections;
using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text.RegularExpressions;

namespace App.Persistence.ProcessData
{
    /// <summary>
    /// Process data models in the "process" schema, on the product's own connection (so a handler's
    /// writes and the engine's save are one transaction). Tables are made from the model classes:
    /// created when missing, extended with a NULL column when a property is added - never dropped or
    /// changed (that is a deliberate migration). process.DataModels records which table a model GUID
    /// owns, so renaming the class keeps its table. The SQL here is written once for every database (names in double
    /// quotes, the catalog read from INFORMATION_SCHEMA); the column types and the few other differences are the engine's.
    /// Process code reads its models through EF (ProcessQueries, SDK 1.17) and writes them here.
    /// </summary>
    public sealed class ProcessDataStore(AppDbContext db, DatabaseEngine engine, ProcessQueries queries, IProcessDataWarnings warnings) : IProcessDataStore
    {
        private readonly AppDbContext db = db;
        private readonly DatabaseEngine engine = engine;
        private readonly ProcessQueries queries = queries;

        public IProcessData For(CompiledProcess code, bool canWrite) => new Data(this, code, canWrite);

        public async Task<IProcessDataTransaction> BeginAsync() =>
            db.Database.CurrentTransaction is null
                ? new Transaction(await db.Database.BeginTransactionAsync())
                : new Transaction(null); // already inside one: the outer one decides

        // Three passes, so models may point to each other in any order and a migration can fix data
        // before a new key checks it: (1) tables and columns, (2) the migration files, (3) foreign keys,
        // unique keys and indexes. The shared modules go first in each pass (SDK 1.14): the processes'
        // models and migrations may use theirs. Each step is its own transaction; a failing one is
        // reported and the rest goes on.
        public async Task<IReadOnlyList<string>> EnsureTablesAsync(IEnumerable<CompiledModule> modules, IEnumerable<CompiledProcess> processes)
        {
            var report = new Report();
            // A module with problems makes nothing (its processes are unavailable anyway).
            var owners = modules.Where(m => m.Problems.Count == 0)
                .Select(m => (Id: m.ModuleId, Name: m.ClassName, m.DataModels, m.Migrations))
                .Concat(processes.Select(p => (Id: p.TemplateId, Name: p.ClassName, p.DataModels, p.Migrations)))
                .ToList();
            var models = owners.SelectMany(o => o.DataModels).ToList();
            if (models.Count > 0 || owners.Any(o => o.Migrations.Count > 0))
            {
                if (!await TableExistsAsync("DataModels"))
                    report.Note("The process schema is missing (process.DataModels); process data models are not available.");
                else
                {
                    var known = await KnownTablesAsync();
                    foreach (var model in models)
                        await Step(report, model, () => EnsureTableAsync(model, known, report));
                    var migrated = new List<IReadOnlyList<DataModelInfo>>();
                    foreach (var owner in owners.Where(o => o.Migrations.Count > 0))
                        if (await MigrateAsync(owner.Id, owner.Name, owner.Migrations, report) > 0)
                            migrated.Add(owner.DataModels);
                    known = await KnownTablesAsync();
                    // What a migration that ran changed is looked at again (2026-12-02, the page designer's "Edit table"): a column it
                    // renamed or dropped is no longer "kept", one it made NOT NULL no longer differs - and one it dropped that the
                    // class still has is added again now.
                    foreach (var model in migrated.SelectMany(m => m))
                    {
                        report.Forget(model);
                        await Step(report, model, () => EnsureTableAsync(model, known, report));
                    }
                    foreach (var model in models)
                        await Step(report, model, () => EnsureKeysAsync(model, known, report));
                }
            }
            warnings.Replace(report.ModelWarnings(), report.OwnerWarnings());
            return report.Lines;
        }

        private async Task Step(Report report, DataModelInfo model, Func<Task> work)
        {
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync();
                await work();
                await transaction.CommitAsync();
            }
            catch (Exception exception)
            {
                report.Warn(model, $"{model.Type.Name}: {exception.Message}");
            }
        }

        // What one run did (every line, for the log) and what it could not do as the code asks: the warnings, by table and by
        // owner, which the page designer shows (IProcessDataWarnings).
        private sealed class Report
        {
            private readonly Dictionary<Guid, List<string>> models = new();
            private readonly Dictionary<Guid, List<string>> owners = new();
            private readonly HashSet<Guid> changed = new();

            public List<string> Lines { get; } = new();

            /// <summary>Something made in a model's table (a table, a column, a key).</summary>
            public void Did(DataModelInfo model, string line)
            {
                Lines.Add(line);
                changed.Add(model.ModelId);
            }

            public bool Changed(DataModelInfo model) => changed.Contains(model.ModelId);

            public void Warn(DataModelInfo model, string line)
            {
                Lines.Add(line);
                Add(models, model.ModelId, line);
            }

            public void Warn(Guid ownerId, string line)
            {
                Lines.Add(line);
                Add(owners, ownerId, line);
            }

            public void Note(string line) => Lines.Add(line);

            /// <summary>The model's warnings so far go (its table is looked at again; the log keeps every line).</summary>
            public void Forget(DataModelInfo model) => models.Remove(model.ModelId);

            public IReadOnlyDictionary<Guid, IReadOnlyList<string>> ModelWarnings() => models.ToDictionary(m => m.Key, m => (IReadOnlyList<string>)m.Value);

            public IReadOnlyDictionary<Guid, IReadOnlyList<string>> OwnerWarnings() => owners.ToDictionary(o => o.Key, o => (IReadOnlyList<string>)o.Value);

            private static void Add(Dictionary<Guid, List<string>> into, Guid key, string line)
            {
                if (!into.TryGetValue(key, out var lines))
                    into[key] = lines = new List<string>();
                lines.Add(line);
            }
        }

        // (1) The table, or the columns it lacks. Never drops or changes a column (a migration does).
        private async Task EnsureTableAsync(DataModelInfo model, Dictionary<Guid, string> known, Report report)
        {
            var table = known.GetValueOrDefault(model.ModelId) ?? model.Table;
            var columns = await ColumnsAsync(table);
            if (columns.Count == 0)
            {
                var definition = string.Join(", ", model.Schema.Select(c => $"{Quote(c.Name)} {engine.ColumnType(c)}{engine.Collate(c)} {(c.IsNullable ? "NULL" : "NOT NULL")}"));
                await ExecuteAsync($"CREATE TABLE {Name(table)} ({Quote("Id")} {engine.GuidType} NOT NULL CONSTRAINT {Quote("PK_" + table)} PRIMARY KEY"
                    + (definition.Length > 0 ? ", " + definition : string.Empty) + ")");
                report.Did(model, $"{model.Type.Name}: created {Name(table)}.");
            }
            else
            {
                var hasRows = await ExistsAsync($"SELECT 1 WHERE EXISTS (SELECT 1 FROM {Name(table)})");
                foreach (var column in model.Schema)
                {
                    var type = engine.ColumnType(column);
                    var made = type + engine.Collate(column);
                    if (!columns.TryGetValue(column.Name, out var existing))
                    {
                        if (column.IsNullable)
                            await ExecuteAsync($"ALTER TABLE {Name(table)} ADD {Quote(column.Name)} {made} NULL");
                        else if (!hasRows)
                            await ExecuteAsync($"ALTER TABLE {Name(table)} ADD {Quote(column.Name)} {made} NOT NULL");
                        else if (column.Default is { } value)
                            await ExecuteAsync($"ALTER TABLE {Name(table)} ADD {Quote(column.Name)} {made} NOT NULL "
                                + $"CONSTRAINT {Quote(DataModels.ConstraintName("DF", table, [column.Name]))} "
                                + $"DEFAULT ({(ReferenceEquals(value, DataModels.Now) ? engine.UtcNow : engine.Literal(value))})");
                        else
                        {
                            await ExecuteAsync($"ALTER TABLE {Name(table)} ADD {Quote(column.Name)} {made} NULL");
                            report.Warn(model, $"{model.Type.Name}.{column.Name} is required but {Name(table)} has rows and no value for them; it was added as NULL. Fill it with a migration (or give it [DefaultValue]).");
                        }
                        report.Did(model, $"{model.Type.Name}: added column {Name(table)}.{column.Name}.");
                    }
                    else if (!string.Equals(existing.Type, type, StringComparison.OrdinalIgnoreCase))
                        report.Warn(model, $"{model.Type.Name}.{column.Name} is {type} in code but {existing.Type} in {Name(table)}; the column was not changed (write a migration).");
                    // Whether it may be empty (2026-11-27: a change of [Required] or of the C# type's "?" was not seen before).
                    else if (existing.Nullable && !column.IsNullable)
                        report.Warn(model, $"{model.Type.Name}.{column.Name} is required in code but may be empty in {Name(table)}; the column was not changed (fill its empty rows and make it NOT NULL with a migration).");
                    else if (!existing.Nullable && column.IsNullable)
                        report.Warn(model, $"{model.Type.Name}.{column.Name} may be empty in code but not in {Name(table)}; a row without it is refused until a migration lets the column be NULL.");
                }
                foreach (var extra in columns.Keys.Where(c => c != "Id" && model.Schema.All(p => !p.Name.Equals(c, StringComparison.OrdinalIgnoreCase))))
                    report.Warn(model, $"{Name(table)}.{extra} is no longer in {model.Type.Name}; it was kept (drop it with a migration if it is not needed)"
                        + (columns[extra].Nullable ? "." : ", and as it may not be empty, a new row is refused until then."));
            }
            if (!known.ContainsKey(model.ModelId))
            {
                await ExecuteAsync($"INSERT INTO {Registry} ({Quote("ModelId")}, {Quote("TableName")}) VALUES (@p0, @p1)", model.ModelId, table);
                known[model.ModelId] = table;
            }
            else if (report.Changed(model))
                await ExecuteAsync($"UPDATE {Registry} SET {Quote("UpdatedAt")} = @p1 WHERE {Quote("ModelId")} = @p0", model.ModelId, DateTime.UtcNow);
        }

        // (2) The migration files of a process or a module not run yet, in name order; one transaction each.
        // The first that fails stops its later ones (they may depend on it) until it is fixed.
        // process.DataMigrations.TemplateWorkflowId holds the owner: the process's template, or the module's GUID.
        // Returns how many ran.
        private async Task<int> MigrateAsync(Guid ownerId, string ownerName, IReadOnlyList<DataMigration> migrations, Report report)
        {
            if (!await TableExistsAsync("DataMigrations"))
            {
                report.Warn(ownerId, $"{ownerName}: process migrations need process.DataMigrations; they were not run.");
                return 0;
            }
            var ran = 0;
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var command = Command($"SELECT {Quote("FileName")} FROM {Migrations} WHERE {Quote("TemplateWorkflowId")} = @p0", ownerId))
            await using (var reader = await command.ExecuteReaderAsync())
                while (await reader.ReadAsync())
                    done.Add(reader.GetString(0));
            foreach (var migration in ForThisDatabase(migrations).Where(m => !done.Contains(m.Name)))
            {
                try
                {
                    await using var transaction = await db.Database.BeginTransactionAsync();
                    foreach (var batch in Batches(migration.Sql))
                        await ExecuteAsync(batch);
                    await ExecuteAsync($"INSERT INTO {Migrations} ({Quote("TemplateWorkflowId")}, {Quote("FileName")}) VALUES (@p0, @p1)", ownerId, migration.Name);
                    await transaction.CommitAsync();
                    report.Note($"{ownerName}: ran migration {migration.Name}.");
                    ran++;
                }
                catch (Exception exception)
                {
                    report.Warn(ownerId, $"{ownerName}: migration {migration.Name} failed and was undone ({exception.Message}); the later ones wait until it is fixed.");
                    return ran;
                }
            }
            return ran;
        }

        // A migration is one name in the record (0013_warehouses.sql). Its file may be written for one database
        // (0013_warehouses.sqlserver.sql, 0013_warehouses.postgresql.sql; DatabaseEngine.Names): this database's own runs in
        // place of a plain one, and a name with only another database's file is not this database's migration. A plain file
        // runs on every database (the customer's own, written for the database they installed).
        private IEnumerable<DataMigration> ForThisDatabase(IReadOnlyList<DataMigration> migrations)
        {
            var engines = string.Join("|", DatabaseEngine.Names.Select(Regex.Escape));
            return migrations
                .Select(m => Regex.Match(m.Name, $@"^(?<name>.+)\.(?<engine>{engines})\.sql$", RegexOptions.IgnoreCase) is { Success: true } own
                    ? (Name: own.Groups["name"].Value + ".sql", Engine: own.Groups["engine"].Value, m.Sql)
                    : (Name: m.Name, Engine: (string?)null, m.Sql))
                .Where(m => m.Engine is null || m.Engine.Equals(engine.Name, StringComparison.OrdinalIgnoreCase))
                .GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderBy(m => m.Engine is null).First())
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .Select(m => new DataMigration(m.Name, m.Sql));
        }

        // An SQL file in batches: a line with only GO separates them (as in sqlcmd).
        private static IEnumerable<string> Batches(string sql) =>
            Regex.Split(sql, @"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
                .Where(b => !string.IsNullOrWhiteSpace(b));

        // (3) Foreign keys, unique keys and indexes the model asks for and the table lacks (by name).
        private async Task EnsureKeysAsync(DataModelInfo model, Dictionary<Guid, string> known, Report report)
        {
            if (!known.TryGetValue(model.ModelId, out var table))
                return;
            foreach (var reference in model.References)
            {
                var name = DataModels.ConstraintName("FK", table, [reference.Property.Name]);
                if (await ExistsAsync("SELECT 1 FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS WHERE CONSTRAINT_TYPE = 'FOREIGN KEY' "
                    + "AND TABLE_SCHEMA = @p0 AND TABLE_NAME = @p1 AND CONSTRAINT_NAME = @p2", DataModels.Schema, table, name))
                    continue;
                var target = TargetOf(reference.Target, known);
                if (target is null)
                {
                    report.Warn(model, $"{model.Type.Name}.{reference.Property.Name}: {reference.Target.Name} has no table yet; the foreign key waits for the next start.");
                    continue;
                }
                var orphans = await CountAsync($"SELECT COUNT(*) FROM {Name(table)} r WHERE r.{Quote(reference.Property.Name)} IS NOT NULL "
                    + $"AND NOT EXISTS (SELECT 1 FROM {target} t WHERE t.{Quote("Id")} = r.{Quote(reference.Property.Name)})");
                if (orphans > 0)
                {
                    report.Warn(model, $"{model.Type.Name}.{reference.Property.Name}: {orphans} row(s) point to no {reference.Target.Name}; the foreign key was not made. Fix the rows with a migration.");
                    continue;
                }
                await ExecuteAsync($"ALTER TABLE {Name(table)} ADD CONSTRAINT {Quote(name)} FOREIGN KEY ({Quote(reference.Property.Name)}) REFERENCES {target} ({Quote("Id")})");
                report.Did(model, $"{model.Type.Name}: foreign key {name} ({reference.Property.Name} -> {reference.Target.Name}).");
            }
            foreach (var index in model.Indexes)
            {
                var name = DataModels.ConstraintName(index.Unique ? "UQ" : "IX", table, index.Columns);
                if (await ExistsAsync(engine.IndexExistsSql, DataModels.Schema, table, name))
                    continue;
                // A unique key ignores NULLs (filtered), so optional columns may stay empty in many rows.
                var nullable = index.Columns.Where(c => model.Schema.First(s => s.Name == c).IsNullable).ToList();
                var filter = index.Unique && nullable.Count > 0 ? " WHERE " + string.Join(" AND ", nullable.Select(c => Quote(c) + " IS NOT NULL")) : string.Empty;
                try
                {
                    await ExecuteAsync($"CREATE {(index.Unique ? "UNIQUE " : string.Empty)}INDEX {Quote(name)} ON {Name(table)} ({string.Join(", ", index.Columns.Select(Quote))}){filter}");
                    report.Did(model, $"{model.Type.Name}: {(index.Unique ? "unique key" : "index")} {name}.");
                }
                catch (DbException exception) when (index.Unique)
                {
                    report.Warn(model, $"{model.Type.Name}: rows already repeat {string.Join(" + ", index.Columns)}, so {name} was not made ({exception.Message}). Fix the rows with a migration.");
                }
            }
        }

        // ---- The page designer's "Edit table" (2026-12-02) --------------------------------------------------------------

        public async Task<TableFacts?> FactsAsync(DataModelInfo model, IReadOnlyCollection<string> columns)
        {
            if (!await TableExistsAsync("DataModels") || !(await KnownTablesAsync()).TryGetValue(model.ModelId, out var table))
                return null;
            var existing = await ColumnsAsync(table);
            if (existing.Count == 0)
                return null;
            // One query: the rows, then per column its values and - text - its longest one.
            var asked = columns.Where(existing.ContainsKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var text = asked.Select(c => model.Schema.FirstOrDefault(s => s.Name.Equals(c, StringComparison.OrdinalIgnoreCase))?.Type == typeof(string)).ToList();
            var parts = new List<string> { "COUNT(*)" };
            for (var i = 0; i < asked.Count; i++)
            {
                parts.Add($"COUNT({Quote(asked[i])})");
                if (text[i])
                    parts.Add($"MAX({engine.TextLength(Quote(asked[i]))})");
            }
            await using var command = Command($"SELECT {string.Join(", ", parts)} FROM {Name(table)}");
            await using var reader = await command.ExecuteReaderAsync();
            await reader.ReadAsync();
            var facts = new Dictionary<string, ColumnFacts>(StringComparer.OrdinalIgnoreCase);
            var at = 1;
            for (var i = 0; i < asked.Count; i++)
            {
                var filled = System.Convert.ToInt32(reader.GetValue(at++));
                int? longest = null;
                if (text[i])
                {
                    longest = reader.IsDBNull(at) ? null : System.Convert.ToInt32(reader.GetValue(at));
                    at++;
                }
                facts[asked[i]] = new ColumnFacts(filled, longest);
            }
            return new TableFacts(table, System.Convert.ToInt32(reader.GetValue(0)), facts);
        }

        public IReadOnlyDictionary<string, string> TableEditScripts(DataModelInfo model, string table, IReadOnlyList<TableColumnChange> changes) =>
            TableEditSql.Scripts(model, table, changes);

        // The table a reference points to: a model's (of the process, another process or a module - by its GUID), or a product table.
        private static string? TargetOf(Type target, Dictionary<Guid, string> known)
        {
            if (DataModels.IsProductTable(target))
                return ProductTables.TableOf(target) is string product ? Quote(product) : null;
            var marker = target.GetCustomAttribute<DataModelAttribute>();
            return marker is not null && known.TryGetValue(marker.ModelId, out var table) ? Name(table) : null;
        }

        // ---- Tables ----------------------------------------------------------------------------

        /// <summary>Which table each model GUID owns (process.DataModels); ProcessQueries reads it with the same SQL.</summary>
        internal static readonly string RegistrySql = $"SELECT {Quote("ModelId")}, {Quote("TableName")} FROM {Name("DataModels")}";

        private async Task<Dictionary<Guid, string>> KnownTablesAsync()
        {
            var known = new Dictionary<Guid, string>();
            await using var command = Command(RegistrySql);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                known[reader.GetGuid(0)] = reader.GetString(1);
            return known;
        }

        // Column name -> its type, written as the engine writes a model's (so the two compare), and whether it may be empty;
        // none: no such table.
        private async Task<Dictionary<string, (string Type, bool Nullable)>> ColumnsAsync(string table)
        {
            var columns = new Dictionary<string, (string Type, bool Nullable)>(StringComparer.OrdinalIgnoreCase);
            await using var command = Command(
                "SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, NUMERIC_PRECISION, NUMERIC_SCALE, DATETIME_PRECISION, IS_NULLABLE "
                + "FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = @p0 AND TABLE_NAME = @p1", DataModels.Schema, table);
            await using var reader = await command.ExecuteReaderAsync();
            int? Number(int i) => reader.IsDBNull(i) ? null : System.Convert.ToInt32(reader.GetValue(i));
            while (await reader.ReadAsync())
                columns[reader.GetString(0)] = (engine.ColumnType(reader.GetString(1), Number(2), Number(3), Number(4), Number(5)),
                    string.Equals(reader.GetString(6), "YES", StringComparison.OrdinalIgnoreCase));
            return columns;
        }

        private Task<bool> TableExistsAsync(string table) =>
            ExistsAsync("SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = @p0 AND TABLE_NAME = @p1", DataModels.Schema, table);

        private async Task<bool> ExistsAsync(string sql, params object[] values)
        {
            await using var command = Command(sql, values);
            return await command.ExecuteScalarAsync() is not null;
        }

        private async Task<int> CountAsync(string sql)
        {
            await using var command = Command(sql);
            return System.Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        private async Task ExecuteAsync(string sql, params object[] values)
        {
            await using var command = Command(sql, values);
            await command.ExecuteNonQueryAsync();
        }

        // A command on the context's connection, in its transaction when there is one; @p0, @p1... are the values.
        private DbCommand Command(string sql, params object?[] values)
        {
            var connection = db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                db.Database.OpenConnection(); // EF keeps it open for the request and closes it on dispose
            var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            for (var i = 0; i < values.Length; i++)
                Parameter(command, $"p{i}", values[i]);
            return command;
        }

        private static void Parameter(DbCommand command, string name, object? value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@" + name;
            parameter.Value = value switch
            {
                null => DBNull.Value,
                Enum e => e.ToString(),
                // Every time is UTC, kept without a time zone: written as it is, whatever kind the code gave it.
                DateTime time => DateTime.SpecifyKind(time, DateTimeKind.Unspecified),
                _ => value
            };
            if (value is DateTime)
                parameter.DbType = DbType.DateTime2; // a moment without a time zone (UTC), and no 1753 floor
            command.Parameters.Add(parameter);
        }

        // A name in double quotes: the same on every database, and kept as it is written (PostgreSQL lowers a bare name).
        private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";

        // A table in the process schema, quoted (process.DataModels is the registry).
        private static string Name(string table) => Quote(DataModels.Schema) + "." + Quote(table);

        private static readonly string Registry = Name("DataModels");

        // process.DataMigrations: which migration files of which process have run.
        private static readonly string Migrations = Name("DataMigrations");

        // ---- What process code sees -----------------------------------------------------------

        private sealed class Data(ProcessDataStore store, CompiledProcess code, bool canWrite) : IProcessData
        {
            public IDataSet<T> Set<T>() where T : class, new()
            {
                var model = Model<T>();
                return new DataSet<T>(store, model, store.queries.TableOf(model), ModelOf, canWrite);
            }

            // The model's rows as EF reads them (SDK 1.17): LINQ on it runs in SQL, with navigations and Include, and joins
            // with the other models and the product tables (one context: ProcessQueries).
            public IQueryable<T> Query<T>() where T : class => store.queries.Rows<T>(Model<T>());

            // Waits for the key, held until the call's transaction ends.
            public void Lock(string key)
            {
                if (!canWrite)
                    throw new InvalidOperationException("Page rules, lists and read-only commands only read process data; lock where data is written (a condition, an action handler or a [Command]).");
                if (string.IsNullOrWhiteSpace(key))
                    throw new ArgumentException("Give the lock a key, e.g. \"stock:\" + itemId.", nameof(key));
                // The product's one lock (AppLocks): one name space for every caller, so two processes changing the same thing wait for each other.
                AppLocks.Take(store.db, store.engine, key);
            }

            // Its own models first, then the shared modules' (SDK 1.14), then another process's (2026-12-06: the table stays that
            // process's). A table of a process whose code has problems is not used until it is fixed - said with that process's problem.
            private DataModelInfo Model<T>() =>
                ModelOf(typeof(T)) ?? throw new InvalidOperationException(store.queries.OwnerOf(typeof(T)) is { Problems.Count: > 0 } owner
                    ? $"{typeof(T).Name} is a table of the process {owner.ClassName}, whose code has problems now ({owner.Problems[0]}); {code.ClassName} reads and writes it again once that is fixed."
                    : $"{typeof(T).Name} is neither a [DataModel] of a process nor of a shared data module.");

            private DataModelInfo? ModelOf(Type type) =>
                code.DataModels.FirstOrDefault(m => m.Type == type) ?? code.SharedModels.FirstOrDefault(m => m.Type == type)
                ?? code.ProcessModels.FirstOrDefault(m => m.Type == type);
        }

        private sealed class DataSet<T>(ProcessDataStore store, DataModelInfo model, string table, Func<Type, DataModelInfo?> modelOf, bool canWrite)
            : IDataSet<T> where T : class, new()
        {
            private readonly string select = "SELECT " + string.Join(", ", new[] { model.Key }.Concat(model.Columns).Select(p => Quote(p.Name))) + " FROM " + Name(table);

            public T? Find(Guid id) => Read(select + $" WHERE {Quote("Id")} = @p0", [id]).FirstOrDefault();

            public IReadOnlyList<T> All() => Read(select, []);

            public IReadOnlyList<T> Where(string condition, object? args = null)
            {
                if (string.IsNullOrWhiteSpace(condition))
                    return All();
                using var command = store.Command(select + " WHERE " + Quoted(condition));
                foreach (var property in args?.GetType().GetProperties() ?? [])
                    Parameter(command, property.Name, property.GetValue(args));
                return Read(command);
            }

            public T Add(T item)
            {
                Writable();
                Write(model, item, insert: true, new HashSet<object>(ReferenceEqualityComparer.Instance));
                return item;
            }

            public void Update(T item)
            {
                Writable();
                Write(model, item, insert: false, new HashSet<object>(ReferenceEqualityComparer.Instance));
            }

            // A row others point to stays (no cascade; user decision 2026-11-27): refused with who points to it, before the
            // database's own foreign key would refuse it in its words.
            public void Remove(Guid id)
            {
                Writable();
                foreach (var dependent in store.queries.Models)
                    foreach (var reference in dependent.References.Where(r => r.Target == typeof(T)))
                        if (store.queries.TableOrNull(dependent) is { } dependents
                            && Exists($"SELECT 1 WHERE EXISTS (SELECT 1 FROM {Name(dependents)} WHERE {Quote(reference.Property.Name)} = @p0)", id))
                            throw new InvalidOperationException($"{typeof(T).Name} {id} is used by {dependent.Type.Name} ({reference.Property.Name}), so it is "
                                + "not removed: a row others point to stays. Remove or change those rows first.");
                Execute($"DELETE FROM {Name(table)} WHERE {Quote("Id")} = @p0", [id]);
            }

            // A row and what its navigations reach (SDK 1.17, as EF writes them): a navigation that is set gives its key column the
            // related row's Id; a related row its table does not have yet is added - the one a navigation points to before the
            // row, the ones in its lists after it, pointing to it; a related row the table has is only pointed to, never written.
            // seen: a graph may come back to a row it has already passed.
            private void Write(DataModelInfo of, object item, bool insert, HashSet<object> seen)
            {
                if (!seen.Add(item))
                    return;
                var id = (Guid)of.Key.GetValue(item)!;
                if (id == Guid.Empty)
                    of.Key.SetValue(item, id = Guid.NewGuid());
                foreach (var reference in of.References.Where(r => r.Navigation is not null))
                    if (reference.Navigation!.GetValue(item) is { } target && modelOf(reference.Target) is { } related)
                    {
                        if (!seen.Contains(target) && !Has(related, target))
                            Write(related, target, insert: true, seen);
                        reference.Property.SetValue(item, related.Key.GetValue(target));
                    }
                if (insert)
                    Insert(of, item);
                else
                    Change(of, item);
                foreach (var list in of.Navigations.Where(n => DataModels.ElementOf(n.PropertyType) is not null))
                    if (list.GetValue(item) is IEnumerable rows && modelOf(DataModels.ElementOf(list.PropertyType)!) is { } listed
                        && listed.References.FirstOrDefault(r => r.Inverse == list) is { } back)
                        foreach (var row in rows.Cast<object>().ToList())
                            if (!seen.Contains(row) && !Has(listed, row))
                            {
                                back.Property.SetValue(row, id);
                                back.Navigation?.SetValue(row, item);
                                Write(listed, row, insert: true, seen);
                            }
            }

            // A model's own times, kept here (SDK 1.16): CreatedAt (DateTime) is the moment the row is added unless the code gave
            // one, and is never changed by an update; UpdatedAt (DateTime?) is the moment of its last update.
            private void Insert(DataModelInfo of, object item)
            {
                if (CreatedAt(of) is { } createdAt && (DateTime)createdAt.GetValue(item)! == default)
                    createdAt.SetValue(item, DateTime.UtcNow);
                var properties = new[] { of.Key }.Concat(of.Columns).ToList();
                Execute($"INSERT INTO {Name(store.queries.TableOf(of))} ({string.Join(", ", properties.Select(p => Quote(p.Name)))}) "
                    + $"VALUES ({string.Join(", ", properties.Select((_, i) => "@p" + i))})",
                    properties.Select(p => p.GetValue(item)).ToArray());
            }

            private void Change(DataModelInfo of, object item)
            {
                // The row keeps the moment it was added; the update is stamped.
                var createdAt = CreatedAt(of);
                var columns = of.Columns.Where(p => p != createdAt).ToList();
                if (columns.Count == 0)
                    return;
                of.Columns.FirstOrDefault(p => p.Name == "UpdatedAt" && p.PropertyType == typeof(DateTime?))?.SetValue(item, DateTime.UtcNow);
                var values = columns.Select(p => p.GetValue(item)).Append(of.Key.GetValue(item)).ToArray();
                var set = string.Join(", ", columns.Select((p, i) => $"{Quote(p.Name)} = @p{i}"));
                if (Execute($"UPDATE {Name(store.queries.TableOf(of))} SET {set} WHERE {Quote("Id")} = @p{columns.Count}", values) == 0)
                    throw new InvalidOperationException($"{of.Type.Name} {of.Key.GetValue(item)} was not found; add it first.");
            }

            private static PropertyInfo? CreatedAt(DataModelInfo of) =>
                of.Columns.FirstOrDefault(p => p.Name == "CreatedAt" && p.PropertyType == typeof(DateTime));

            // Whether the table already has the row (by its Id; a row without one is new).
            private bool Has(DataModelInfo of, object row) =>
                of.Key.GetValue(row) is Guid id && id != Guid.Empty
                && Exists($"SELECT 1 WHERE EXISTS (SELECT 1 FROM {Name(store.queries.TableOf(of))} WHERE {Quote("Id")} = @p0)", id);

            private bool Exists(string sql, params object?[] values)
            {
                using var command = store.Command(sql, values);
                return command.ExecuteScalar() is not null;
            }

            // A condition as process code writes it ("ItemId = @item AND Kind = @kind") with the model's column names quoted,
            // so it reads the same on every database (PostgreSQL would take a bare ItemId as itemid). Text in single
            // quotes, @values and names already quoted are left as they are.
            private string Quoted(string condition)
            {
                var names = new[] { model.Key }.Concat(model.Columns).ToDictionary(p => p.Name, p => p.Name, StringComparer.OrdinalIgnoreCase);
                var pattern = $@"'(?:[^']|'')*'|(?<![@\w""\[.])\b({string.Join("|", names.Keys.Select(Regex.Escape))})\b(?![\w""\]])";
                return Regex.Replace(condition, pattern, m => m.Groups[1].Success ? Quote(names[m.Groups[1].Value]) : m.Value, RegexOptions.IgnoreCase);
            }

            private void Writable()
            {
                if (!canWrite)
                    throw new InvalidOperationException("Page rules ([FieldStates], [Defaults], [Validate], [Lookup]), lists and read-only commands ([Command(ReadOnly = true)]) only read process data; write it in a condition, an action handler or a [Command].");
            }

            private int Execute(string sql, object?[] values)
            {
                using var command = store.Command(sql, values);
                return command.ExecuteNonQuery();
            }

            private List<T> Read(string sql, object?[] values)
            {
                using var command = store.Command(sql, values);
                return Read(command);
            }

            private List<T> Read(DbCommand command)
            {
                var rows = new List<T>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var row = new T();
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        var property = i == 0 ? model.Key : model.Columns[i - 1];
                        if (!reader.IsDBNull(i))
                            property.SetValue(row, Convert(reader.GetValue(i), property));
                    }
                    rows.Add(row);
                }
                return rows;
            }

            private static object? Convert(object value, PropertyInfo property)
            {
                var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                if (type.IsEnum)
                    return Enum.TryParse(type, (string)value, ignoreCase: true, out var parsed) ? parsed : null;
                return type.IsInstanceOfType(value) ? value : System.Convert.ChangeType(value, type);
            }
        }

        // Disposed without Commit, it is rolled back out loud, not only dropped: EF tells a rollback to its interceptors
        // (DataChangeInterceptor), a disposal it does not - the read caches have to hear that the changes are gone.
        private sealed class Transaction(IDbContextTransaction? transaction) : IProcessDataTransaction
        {
            private bool committed;

            public async Task CommitAsync()
            {
                if (transaction is not null)
                    await transaction.CommitAsync();
                committed = true;
            }

            public async ValueTask DisposeAsync()
            {
                if (transaction is null)
                    return;
                try
                {
                    if (!committed)
                        await transaction.RollbackAsync();
                }
                catch (Exception)
                {
                    // already ended by the server (a deadlock victim, a dropped connection): nothing is kept either way
                }
                finally
                {
                    await transaction.DisposeAsync();
                }
            }
        }
    }
}
