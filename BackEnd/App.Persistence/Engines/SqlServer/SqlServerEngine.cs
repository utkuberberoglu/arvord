using App.Application.Features.Chat;
using App.Application.Features.Processes;
using App.Application.Features.Search;
using App.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace App.Persistence.Engines.SqlServer
{
    /// <summary>Microsoft SQL Server (Express is enough up to its limits).</summary>
    public sealed class SqlServerEngine : DatabaseEngine
    {
        public static readonly SqlServerEngine Instance = new();

        private SqlServerEngine() { }

        public override string Name => "SqlServer";

        public override void Use(DbContextOptionsBuilder options, string connectionString) =>
            options.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(PersistenceAssembly).Assembly.FullName));

        public override void UseConnection(DbContextOptionsBuilder options, System.Data.Common.DbConnection connection) =>
            options.UseSqlServer(connection);

        public override void AddContext(IServiceCollection services, string connectionString, Action<IServiceProvider, DbContextOptionsBuilder> more) =>
            AddContext<SqlServerContext>(services, connectionString, more);

        public override void AddSearch(IServiceCollection services)
        {
            services.AddScoped<IArchiveSearch, SqlServerArchiveSearch>();
            services.AddScoped<IMessageSearch, SqlServerMessageSearch>();
            services.AddScoped<App.Application.Features.Projects.ITicketSearch, SqlServerTicketSearch>();
        }

        public override string LockSql =>
            "DECLARE @r INT; EXEC @r = sp_getapplock @Resource = @p0, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = -1; SELECT @r";

        public override string Text(string value) => "N'" + value.Replace("'", "''") + "'";

        public override string Bool(string condition) => $"CAST(CASE WHEN {condition} THEN 1 ELSE 0 END AS BIT)";

        public override string GuidType => "UNIQUEIDENTIFIER";

        public override string TimeType => "DATETIME2(0)";

        protected override string True => "1";

        protected override string False => "0";

        // ---- The schema ----

        public override string NewId => "NEWSEQUENTIALID()";

        public override string UtcNow => "SYSUTCDATETIME()";

        public override string NextValue(string sequence) => $"NEXT VALUE FOR dbo.{sequence}";

        // [Names] stay as they are; text becomes N'...' (beyond ASCII too); {false} / {true} are 0 / 1.
        public override string Sql(string template) =>
            Regex.Replace(template, "'(?:[^']|'')*'", m => "N" + m.Value).Replace("{false}", "0").Replace("{true}", "1");

        public override string CaseSensitiveCollation => "Latin1_General_BIN2";

        public override Type IdGenerator => typeof(SequentialGuidValueGenerator);

        // ---- At start ----

        public override void BeforeMigrations(AppDbContext db, ILogger logger)
        {
            MakeDatabase(db.Database.GetConnectionString()!, logger);
            ReadCommittedSnapshot(db.Database.GetConnectionString()!, logger);
            SqlServerTakeOver.Run(db, logger);
        }

        // A reader sees the last committed rows instead of waiting for a writer's locks, as on PostgreSQL (user decision
        // 2026-11-03, found by the tests): with SQL Server's default, people working at the same time wait for each other and
        // deadlock, and a request gives up at the command's timeout. Turned on once, before anything else opens the
        // database: it needs the database to itself for a moment, so other connections' open work is rolled back (a
        // management tool connected to it reconnects). Without the right to change the database it warns and goes on.
        private static void ReadCommittedSnapshot(string connectionString, ILogger logger)
        {
            var target = new SqlConnectionStringBuilder(connectionString) { Pooling = false };
            using var connection = new SqlConnection(target.ConnectionString);
            connection.Open();
            using var check = new SqlCommand("SELECT is_read_committed_snapshot_on FROM sys.databases WHERE database_id = DB_ID()", connection);
            if (check.ExecuteScalar() is not false)
                return;
            try
            {
                using var turnOn = new SqlCommand("ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE", connection) { CommandTimeout = 120 };
                turnOn.ExecuteNonQuery();
                SqlConnection.ClearAllPools(); // a pooled connection it closed must not be handed out
                logger.LogWarning("Database (SqlServer): {Name} reads committed rows without waiting for writers now (READ_COMMITTED_SNAPSHOT).", target.InitialCatalog);
            }
            catch (SqlException error)
            {
                logger.LogWarning("Database (SqlServer): READ_COMMITTED_SNAPSHOT could not be turned on for {Name} ({Message}); people working at the same "
                    + "time may wait for each other. A database owner turns it on: ALTER DATABASE [{Name}] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE",
                    target.InitialCatalog, error.Message, target.InitialCatalog);
            }
        }

        // A new installation may name a database that is not there yet: it is made here, on the server's master (with the
        // server's defaults, as EF would), so EF never logs a failed connection to it. The probe is not pooled: the pool would
        // keep its failure for a few seconds and hand it to EF.
        private static void MakeDatabase(string connectionString, ILogger logger)
        {
            var target = new SqlConnectionStringBuilder(connectionString) { Pooling = false };
            SqlException missing;
            try
            {
                using var probe = new SqlConnection(target.ConnectionString);
                probe.Open();
                return;
            }
            catch (SqlException error) when (error.Number == 4060 && target.InitialCatalog.Length > 0)
            {
                missing = error;
            }
            var server = new SqlConnectionStringBuilder(target.ConnectionString) { InitialCatalog = "master" };
            using var connection = new SqlConnection(server.ConnectionString);
            connection.Open();
            using var command = new SqlCommand("IF DB_ID(@name) IS NULL BEGIN DECLARE @sql NVARCHAR(400) = N'CREATE DATABASE ' + QUOTENAME(@name); "
                + "EXEC (@sql); SELECT 1; END", connection);
            command.Parameters.AddWithValue("@name", target.InitialCatalog);
            if (command.ExecuteScalar() is null)
                throw missing; // it is there, but this login may not open it
            logger.LogWarning("Database (SqlServer): {Name} was made.", target.InitialCatalog);
        }

        // Full-Text Search is a component of its own (Express "with Advanced Services"); without it the search screen says so
        // (UnavailableReasonAsync). With it, the catalog and the two indexes are made once: accent-insensitive, Turkish word
        // breaking (1055). Full-text DDL runs outside a transaction.
        public override void EnsureSearch(AppDbContext db, ILogger logger)
        {
            if (Convert.ToInt32(Scalar(db, "SELECT CAST(FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') AS int)")) != 1)
                return;
            if (Scalar(db, "SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'BpmSearch'") is null)
                db.Database.ExecuteSqlRaw("CREATE FULLTEXT CATALOG BpmSearch WITH ACCENT_SENSITIVITY = OFF");
            foreach (var table in new[] { "WorkflowSteps", "ChannelMessages", "ProjectTickets", "ProjectTicketComments" })
                if (Scalar(db, $"SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.{table}')") is null)
                {
                    var create = $"CREATE FULLTEXT INDEX ON dbo.{table} (SearchText LANGUAGE 1055) KEY INDEX PK_{table} ON BpmSearch WITH CHANGE_TRACKING AUTO"; // fixed names
                    db.Database.ExecuteSqlRaw(create);
                    logger.LogWarning("Search: the full-text index on {Table} was made; it fills in the background.", table);
                }
        }

        // ---- Process data tables ----

        public override string ColumnType(ColumnShape column)
        {
            var type = column.Type;
            if (type.IsEnum) return "NVARCHAR(100)";
            if (type == typeof(string)) return column.Length is int length ? $"NVARCHAR({length})" : "NVARCHAR(MAX)";
            if (type == typeof(int)) return "INT";
            if (type == typeof(long)) return "BIGINT";
            if (type == typeof(decimal)) return $"DECIMAL({column.Precision},{column.Scale})";
            if (type == typeof(double)) return "FLOAT";
            if (type == typeof(bool)) return "BIT";
            if (type == typeof(DateTime)) return TimeType;
            if (type == typeof(Guid)) return GuidType;
            throw new ArgumentException($"{type.Name} cannot be stored.", nameof(column));
        }

        public override string ColumnType(string dataType, int? length, int? precision, int? scale, int? timePrecision) =>
            dataType.ToUpperInvariant() switch
            {
                "NVARCHAR" => length is null or -1 ? "NVARCHAR(MAX)" : $"NVARCHAR({length})",
                "DECIMAL" => $"DECIMAL({precision},{scale})",
                "DATETIME2" => $"DATETIME2({timePrecision})",
                var other => other
            };

        public override string IndexExistsSql =>
            "SELECT 1 FROM sys.indexes WHERE name = @p2 AND object_id = OBJECT_ID(QUOTENAME(@p0) + '.' + QUOTENAME(@p1))";

        // NVARCHAR(n) counts UTF-16 units, two bytes each (LEN would leave trailing spaces out).
        public override string TextLength(string expression) => $"DATALENGTH({expression}) / 2";
    }
}
