using App.Application.Features.Chat;
using App.Application.Features.Processes;
using App.Application.Features.Search;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.ValueGeneration;
using System.Text.RegularExpressions;

namespace App.Persistence.Engines.PostgreSql
{
    /// <summary>
    /// PostgreSQL 18 or later (free, no limits on size or users). The tables, columns and keys have the same names as on SQL
    /// Server, in double quotes ("Users"."Email"); text compares without regard to case as SQL Server's default does; every
    /// time is kept as on SQL Server, a moment in UTC without a time zone.
    /// </summary>
    public sealed class PostgreSqlEngine : DatabaseEngine
    {
        public static readonly PostgreSqlEngine Instance = new();

        /// <summary>
        /// The collation of every text column: case-insensitive, accents counting (ICU "und-u-ks-level2"), as SQL Server's
        /// SQL_Latin1_General_CP1_CI_AS - so e-mail sign-in, unique names and searches behave the same on both databases.
        /// PostgreSQL 18 is the first to run LIKE with such a collation, hence the version this engine needs.
        /// </summary>
        public const string TextCollation = "ci";

        public const int MinimumVersion = 18;

        private PostgreSqlEngine()
        {
            // Times as on SQL Server: a DateTime is "timestamp without time zone" and is written whatever its kind (every time
            // in this product is UTC). Without it Npgsql refuses a UTC DateTime for such a column, or a local one for the other.
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        }

        public override string Name => "PostgreSql";

        public override void Use(DbContextOptionsBuilder options, string connectionString) =>
            options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(PersistenceAssembly).Assembly.FullName));

        public override void UseConnection(DbContextOptionsBuilder options, System.Data.Common.DbConnection connection) =>
            options.UseNpgsql(connection);

        public override void AddContext(IServiceCollection services, string connectionString, Action<IServiceProvider, DbContextOptionsBuilder> more) =>
            AddContext<PostgreSqlContext>(services, connectionString, more);

        public override void AddSearch(IServiceCollection services)
        {
            services.AddScoped<IArchiveSearch, PostgreSqlArchiveSearch>();
            services.AddScoped<IMessageSearch, PostgreSqlMessageSearch>();
            services.AddScoped<App.Application.Features.Projects.ITicketSearch, PostgreSqlTicketSearch>();
        }

        // A transaction-level advisory lock on the key's 64-bit hash; it waits, and goes with the transaction.
        public override string LockSql => "SELECT 0 FROM pg_advisory_xact_lock(hashtextextended(@p0, 0))";

        public override string Text(string value) => "'" + value.Replace("'", "''") + "'";

        public override string Bool(string condition) => $"({condition})";

        public override string GuidType => "uuid";

        public override string TimeType => "timestamp(0) without time zone";

        protected override string True => "TRUE";

        protected override string False => "FALSE";

        // ---- The schema ----

        public override string NewId => "gen_random_uuid()";

        public override string UtcNow => "(now() AT TIME ZONE 'utc')";

        public override string NextValue(string sequence) => $"nextval('\"{sequence}\"')";

        // Outside the text: [Name] becomes "Name", {false} / {true} FALSE / TRUE, ISJSON(x) = 1 the JSON test (x IS JSON).
        public override string Sql(string template) =>
            string.Concat(Regex.Split(template, "('(?:[^']|'')*')").Select((part, i) => i % 2 == 1 ? part
                : Regex.Replace(Regex.Replace(part, @"\[(\w+)\]", "\"$1\""), @"ISJSON\(([^()]*)\)\s*=\s*1", "($1 IS JSON)", RegexOptions.IgnoreCase)
                    .Replace("{false}", "FALSE").Replace("{true}", "TRUE")));

        public override string CaseSensitiveCollation => "C";

        public override Type IdGenerator => typeof(NpgsqlSequentialGuidValueGenerator);

        public override void ConfigureModel(ModelBuilder model)
        {
            model.HasCollation(TextCollation, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
            foreach (var property in model.Model.GetEntityTypes().SelectMany(t => t.GetDeclaredProperties()))
                if (property.GetProviderClrType() is null && property.ClrType == typeof(string) || property.GetProviderClrType() == typeof(string))
                    if (property.GetCollation() is null)
                        property.SetCollation(TextCollation);
            // A unique index counts empty values as equal, as on SQL Server: PostgreSQL would let any number of rows with a
            // NULL in one of its columns through (a second general rule of a code, two company workflows of one name). An
            // index meant for several empty values says so with its filter ([X] IS NOT NULL), on both databases. One that
            // holds the row's key is unique by the key alone (and a composite key may point at it): left as it is.
            foreach (var index in model.Model.GetEntityTypes().SelectMany(t => t.GetDeclaredIndexes()))
                if (index.IsUnique && index.Properties.Any(p => p.IsNullable)
                    && index.DeclaringEntityType.FindPrimaryKey() is { } key && !key.Properties.All(index.Properties.Contains))
                    index.SetAreNullsDistinct(false);
        }

        // ---- At start ----

        // A new installation may name a database that is not there yet: it is made here, on the server's own database "postgres"
        // (with the server's defaults, as EF would), so EF never logs a failed connection to it. Then the server's version, the
        // database's encoding and whose it is are checked.
        public override void BeforeMigrations(AppDbContext db, ILogger logger)
        {
            var target = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
            using var connection = new NpgsqlConnection(target.ConnectionString);
            try
            {
                connection.Open();
            }
            catch (PostgresException missing) when (missing.SqlState == PostgresErrorCodes.InvalidCatalogName)
            {
                var server = new NpgsqlConnectionStringBuilder(target.ConnectionString) { Database = "postgres", Pooling = false };
                using (var maintenance = new NpgsqlConnection(server.ConnectionString))
                {
                    maintenance.Open();
                    CheckVersion(maintenance);
                    using var create = new NpgsqlCommand($"CREATE DATABASE \"{target.Database!.Replace("\"", "\"\"")}\"", maintenance);
                    create.ExecuteNonQuery();
                }
                logger.LogWarning("Database (PostgreSql): {Name} was made.", target.Database);
                connection.Open();
            }
            CheckVersion(connection);
            if (ValueOf(connection, "SELECT pg_encoding_to_char(encoding) FROM pg_database WHERE datname = current_database()") is string encoding && encoding != "UTF8")
                throw new InvalidOperationException($"The database {target.Database} is in {encoding}; Arvord needs UTF8. Make it with "
                    + $"CREATE DATABASE \"{target.Database}\" ENCODING 'UTF8' TEMPLATE template0 (and a UTF-8 locale), or leave it to the API on a server whose default is UTF8.");
            const string tables = "SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema')";
            if (Convert.ToInt64(ValueOf(connection, tables + " AND tablename = '__EFMigrationsHistory'")) == 0)
            {
                // As on SQL Server: a database with tables but no migration record is somebody else's.
                if (Convert.ToInt64(ValueOf(connection, tables)) > 0)
                    throw new InvalidOperationException("The database has tables, but no __EFMigrationsHistory: "
                        + "ConnectionStrings:Database must name an empty database or this product's own.");
                // EF's PostgreSQL provider reads its migration record without asking whether it is there, and logs the failure
                // on an empty database; the record is made first, as Migrate would make it.
                db.Database.ExecuteSqlRaw(db.GetService<IHistoryRepository>().GetCreateIfNotExistsScript());
            }
        }

        private static object? ValueOf(NpgsqlConnection connection, string sql)
        {
            using var command = new NpgsqlCommand(sql, connection);
            return command.ExecuteScalar();
        }

        private static void CheckVersion(NpgsqlConnection connection)
        {
            if (connection.PostgreSqlVersion.Major < MinimumVersion)
                throw new InvalidOperationException($"This is PostgreSQL {connection.PostgreSqlVersion}; Arvord needs PostgreSQL {MinimumVersion} or later.");
        }

        // The search: words in a tsvector over the text without accents (as SQL Server's accent-insensitive catalog), with a
        // GIN index on each of the two tables. unaccent is one of PostgreSQL's own extensions (trusted, so the database's
        // owner may add it); "SearchWords" wraps it, so an index can use it.
        public override void EnsureSearch(AppDbContext db, ILogger logger)
        {
            if (Scalar(db, "SELECT 1 FROM pg_proc WHERE proname = 'SearchWords'") is null)
            {
                db.Database.ExecuteSqlRaw("CREATE EXTENSION IF NOT EXISTS unaccent");
                db.Database.ExecuteSqlRaw("""
                    CREATE OR REPLACE FUNCTION "SearchWords"(text) RETURNS tsvector LANGUAGE sql IMMUTABLE PARALLEL SAFE
                    AS $$ SELECT to_tsvector('simple', public.unaccent('public.unaccent', coalesce($1, ''))) $$
                    """);
            }
            foreach (var (table, index) in new[] { ("WorkflowSteps", "IX_WfSteps_SearchWords"), ("ChannelMessages", "IX_ChanMessages_SearchWords"),
                ("ProjectTickets", "IX_ProjTickets_SearchWords"), ("ProjectTicketComments", "IX_ProjTicketComments_SearchWords") })
                if (Scalar(db, $"SELECT 1 FROM pg_indexes WHERE indexname = '{index}'") is null)
                {
                    var create = $"CREATE INDEX \"{index}\" ON \"{table}\" USING GIN (\"SearchWords\"(\"SearchText\"))"; // fixed names
                    db.Database.ExecuteSqlRaw(create);
                    logger.LogWarning("Search: the full-text index on {Table} was made.", table);
                }
        }

        /// <summary>The words of a search as PostgreSQL's query: every word as a word start ("leave:* &amp; holiday:*").</summary>
        internal static string Query(IEnumerable<string> words) => string.Join(" & ", words.Select(w => w + ":*"));

        // ---- Process data tables ----

        public override string ColumnType(ColumnShape column)
        {
            var type = column.Type;
            if (type.IsEnum) return "varchar(100)";
            if (type == typeof(string)) return column.Length is int length ? $"varchar({length})" : "text";
            if (type == typeof(int)) return "integer";
            if (type == typeof(long)) return "bigint";
            if (type == typeof(decimal)) return $"numeric({column.Precision},{column.Scale})";
            if (type == typeof(double)) return "double precision";
            if (type == typeof(bool)) return "boolean";
            if (type == typeof(DateTime)) return TimeType;
            if (type == typeof(Guid)) return GuidType;
            throw new ArgumentException($"{type.Name} cannot be stored.", nameof(column));
        }

        public override string Collate(ColumnShape column) =>
            column.Type == typeof(string) || column.Type.IsEnum ? $" COLLATE \"{TextCollation}\"" : "";

        public override string ColumnType(string dataType, int? length, int? precision, int? scale, int? timePrecision) =>
            dataType switch
            {
                "character varying" => $"varchar({length})",
                "numeric" => $"numeric({precision},{scale})",
                "timestamp without time zone" => $"timestamp({timePrecision}) without time zone",
                var other => other
            };

        public override string IndexExistsSql => "SELECT 1 FROM pg_indexes WHERE schemaname = @p0 AND tablename = @p1 AND indexname = @p2";

        public override string TextLength(string expression) => $"char_length({expression})";
    }
}
