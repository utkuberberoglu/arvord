using Microsoft.Data.SqlClient;
using Npgsql;

namespace App.Testing
{
    /// <summary>
    /// A database the tests make and drop on a server (TestServers): its name always starts with "arvord_test_", and only
    /// such a database is ever dropped. The API makes it itself at its start (the engine's BeforeMigrations), as on a new
    /// installation.
    /// </summary>
    public static class ScratchDatabase
    {
        public const string Prefix = "arvord_test_";

        public static string NewName() => $"{Prefix}{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}";

        /// <summary>The server's connection with the scratch database in place of whatever database it named.</summary>
        public static string ConnectionFor(string engine, string server, string database) => engine switch
        {
            "SqlServer" => new SqlConnectionStringBuilder(server) { InitialCatalog = database }.ConnectionString,
            "PostgreSql" => new NpgsqlConnectionStringBuilder(server) { Database = database }.ConnectionString,
            _ => throw new ArgumentException($"Unknown database engine \"{engine}\".", nameof(engine))
        };

        /// <summary>The database's name in a connection (to check the API runs on the scratch one).</summary>
        public static string DatabaseOf(string engine, string connection) => engine switch
        {
            "SqlServer" => new SqlConnectionStringBuilder(connection).InitialCatalog,
            "PostgreSql" => new NpgsqlConnectionStringBuilder(connection).Database ?? string.Empty,
            _ => string.Empty
        };

        /// <summary>
        /// Drops the test databases an earlier run left behind (a run that was killed before its end): only those named by
        /// NewName and made more than a day ago, so a run going on at the same time on the same server keeps its own.
        /// </summary>
        public static IReadOnlyList<string> DropLeftovers(string engine, string server)
        {
            var dropped = new List<string>();
            foreach (var name in Names(engine, server))
                if (DateTime.TryParseExact(name.Substring(Prefix.Length, 14), "yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var made)
                    && made < DateTime.UtcNow.AddDays(-1))
                {
                    Drop(engine, server, name);
                    dropped.Add(name);
                }
            return dropped;
        }

        private static List<string> Names(string engine, string server)
        {
            var names = new List<string>();
            if (engine == "SqlServer")
            {
                using var connection = new SqlConnection(new SqlConnectionStringBuilder(server) { InitialCatalog = "master", Pooling = false }.ConnectionString);
                connection.Open();
                using var command = new SqlCommand("SELECT name FROM sys.databases WHERE name LIKE 'arvord[_]test[_]%'", connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    names.Add(reader.GetString(0));
            }
            else if (engine == "PostgreSql")
            {
                using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString);
                connection.Open();
                using var command = new NpgsqlCommand("SELECT datname FROM pg_database WHERE datname LIKE 'arvord\\_test\\_%'", connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    names.Add(reader.GetString(0));
            }
            return names.Where(n => n.Length >= Prefix.Length + 14).ToList();
        }

        /// <summary>Drops the scratch database (its open connections first); a name without the prefix is refused.</summary>
        public static void Drop(string engine, string server, string database)
        {
            if (!database.StartsWith(Prefix, StringComparison.Ordinal))
                throw new InvalidOperationException($"\"{database}\" is not a test database; only {Prefix}* databases are dropped.");
            if (engine == "SqlServer")
            {
                SqlConnection.ClearAllPools();
                using var connection = new SqlConnection(new SqlConnectionStringBuilder(server) { InitialCatalog = "master", Pooling = false }.ConnectionString);
                connection.Open();
                // EXEC () takes variables and literals only (no QUOTENAME() inside it): the statement is built first.
                using var command = new SqlCommand("IF DB_ID(@name) IS NOT NULL BEGIN DECLARE @sql NVARCHAR(600) = N'ALTER DATABASE ' + QUOTENAME(@name) "
                    + "+ N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@name); EXEC (@sql); END", connection);
                command.Parameters.AddWithValue("@name", database);
                command.ExecuteNonQuery();
            }
            else if (engine == "PostgreSql")
            {
                NpgsqlConnection.ClearAllPools();
                using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString);
                connection.Open();
                using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database.Replace("\"", "\"\"")}\" WITH (FORCE)", connection);
                command.ExecuteNonQuery();
            }
        }
    }
}
