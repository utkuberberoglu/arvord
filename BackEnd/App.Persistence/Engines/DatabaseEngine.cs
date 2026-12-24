using App.Application.Features.Processes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace App.Persistence.Engines
{
    /// <summary>
    /// One database product (user decision 2026-11-02: the customer installs SQL Server or PostgreSQL; another one can be
    /// added later). Everything that differs between the products is in its subclass (Engines/&lt;Name&gt;/), so the rest of
    /// the code does not know which one runs; the setting Database:Engine picks it. The SQL the code still writes by hand is
    /// otherwise written once, in the part both understand: names in double quotes, the product's tables without a schema.
    /// </summary>
    public abstract class DatabaseEngine
    {
        /// <summary>The engine a setting names (none: SQL Server, as before the setting existed). A new database adds a line here and its name to Names.</summary>
        public static DatabaseEngine For(string? name) => (name ?? "SqlServer").Trim().ToLowerInvariant() switch
        {
            "sqlserver" => SqlServer.SqlServerEngine.Instance,
            "postgresql" => PostgreSql.PostgreSqlEngine.Instance,
            _ => throw new InvalidOperationException($"Database:Engine is \"{name}\"; it can be {string.Join(" or ", Names)}.")
        };

        /// <summary>Every engine's name (the setting's values; a process migration written for one: 0013_x.postgresql.sql).</summary>
        public static readonly IReadOnlyList<string> Names = ["SqlServer", "PostgreSql"];

        /// <summary>Its name as the setting writes it.</summary>
        public abstract string Name { get; }

        /// <summary>EF on this database.</summary>
        public abstract void Use(DbContextOptionsBuilder options, string connectionString);

        /// <summary>
        /// EF on a connection that is already there (the process data's context on the product's own, so they share it and
        /// its transaction; ProcessQueries). EF does not close or dispose a connection it is given.
        /// </summary>
        public abstract void UseConnection(DbContextOptionsBuilder options, System.Data.Common.DbConnection connection);

        /// <summary>
        /// AppDbContext on this database: its own subclass (Engines/&lt;Name&gt;/&lt;Name&gt;Context), whose migrations are this
        /// database's. more: what every database gets the same (the interceptors).
        /// </summary>
        public abstract void AddContext(IServiceCollection services, string connectionString, Action<IServiceProvider, DbContextOptionsBuilder> more);

        protected void AddContext<TContext>(IServiceCollection services, string connectionString, Action<IServiceProvider, DbContextOptionsBuilder> more)
            where TContext : App.Repositories.AppDbContext =>
            services.AddDbContext<App.Repositories.AppDbContext, TContext>((provider, options) =>
            {
                Use(options, connectionString);
                more(provider, options);
            });

        // ---- The schema (AppDbContext's model, so its migrations) ---------------------------------------------------

        /// <summary>The SQL of a new id, of the moment now (UTC), of a sequence's next number.</summary>
        public abstract string NewId { get; }

        public abstract string UtcNow { get; }

        public abstract string NextValue(string sequence);

        /// <summary>
        /// A check or a filter written once for every database: names in [brackets], text in 'quotes', yes/no as {false} and
        /// {true}, ISJSON(x) = 1 for "x holds JSON".
        /// </summary>
        public abstract string Sql(string template);

        /// <summary>The collation of a column compared exactly (case and accents count): the chat's emoji.</summary>
        public abstract string CaseSensitiveCollation { get; }

        /// <summary>
        /// What makes a new id in the application. EF made the ids so before the database had a default for them, and goes on
        /// so (code may use an entity's Id before it is saved).
        /// </summary>
        public abstract Type IdGenerator { get; }

        /// <summary>What this database needs on the model once it is built (column types, collations); none by default.</summary>
        public virtual void ConfigureModel(ModelBuilder model) { }

        // ---- At start (DatabaseSetup) ------------------------------------------------------------------------------

        /// <summary>
        /// What this database makes, checks or takes over before its migrations run: a database that is not there yet is made
        /// (quietly, on the server's own database); SQL Server takes over a database made before the schema came from the model
        /// (db/legacy: schema.sql + migrations, version 55) once; PostgreSQL checks it is 18 or later and UTF8. A database it
        /// cannot run on stops the start (an exception with the reason).
        /// </summary>
        public abstract void BeforeMigrations(App.Repositories.AppDbContext db, Microsoft.Extensions.Logging.ILogger logger);

        /// <summary>Its full-text search index, made when it is missing and can be (it may be run again).</summary>
        public abstract void EnsureSearch(App.Repositories.AppDbContext db, Microsoft.Extensions.Logging.ILogger logger);

        /// <summary>One value of SQL run on the context's connection (in its transaction when there is one).</summary>
        internal static object? Scalar(App.Repositories.AppDbContext db, string sql)
        {
            var connection = db.Database.GetDbConnection();
            db.Database.OpenConnection();
            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
                var value = command.ExecuteScalar();
                return value is DBNull ? null : value;
            }
            finally
            {
                db.Database.CloseConnection();
            }
        }

        /// <summary>Its own full-text searches: the archive's (IArchiveSearch) and the chat's (IMessageSearch).</summary>
        public abstract void AddSearch(IServiceCollection services);

        /// <summary>A named lock held until the transaction ends: @p0 is the key; the one value it gives is below 0 when it failed.</summary>
        public abstract string LockSql { get; }

        /// <summary>A piece of text as a literal (characters outside ASCII included).</summary>
        public abstract string Text(string value);

        /// <summary>A yes/no condition as a value in a SELECT list.</summary>
        public abstract string Bool(string condition);

        /// <summary>The column type of an id and of a moment (UTC).</summary>
        public abstract string GuidType { get; }

        public abstract string TimeType { get; }

        // ---- Process data tables (ProcessDataStore) --------------------------------------------------------------

        /// <summary>The column type of a process model's property.</summary>
        public string ColumnType(DataColumn column) => ColumnType(ColumnShape.Of(column));

        /// <summary>The column type of a column of this shape (a property as its class declares it, or will: "Edit table").</summary>
        public abstract string ColumnType(ColumnShape column);

        /// <summary>What follows the type of a text column when it is made (PostgreSQL: its case-insensitive collation); none by default.</summary>
        public string Collate(DataColumn column) => Collate(ColumnShape.Of(column));

        public virtual string Collate(ColumnShape column) => "";

        /// <summary>A text value's length in the characters a text column's length counts (SQL Server: UTF-16 units, as NVARCHAR(n)).</summary>
        public abstract string TextLength(string expression);

        /// <summary>
        /// A column's type as INFORMATION_SCHEMA.COLUMNS describes it, written as ColumnType writes it, so the type in the
        /// database and the type in code can be compared.
        /// </summary>
        public abstract string ColumnType(string dataType, int? length, int? precision, int? scale, int? timePrecision);

        /// <summary>A value as a literal: a column's value for the rows already there (bool, number, text).</summary>
        public string Literal(object value) => value switch
        {
            bool flag => flag ? True : False,
            string text => Text(text),
            IFormattable number => number.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => throw new ArgumentException($"{value.GetType().Name} has no literal.", nameof(value))
        };

        protected abstract string True { get; }

        protected abstract string False { get; }

        /// <summary>Gives a row when the index exists: @p0 its schema, @p1 its table, @p2 its name.</summary>
        public abstract string IndexExistsSql { get; }
    }
}
