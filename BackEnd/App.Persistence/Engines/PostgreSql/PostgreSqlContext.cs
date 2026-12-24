using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace App.Persistence.Engines.PostgreSql
{
    /// <summary>AppDbContext on PostgreSQL. Its migrations (Migrations/ next to it) are generated from the one model.</summary>
    public sealed class PostgreSqlContext(DbContextOptions<PostgreSqlContext> options) : AppDbContext(options, PostgreSqlEngine.Instance);

    /// <summary>For dotnet ef (migrations add): the model alone; it connects to no database.</summary>
    public sealed class PostgreSqlContextFactory : IDesignTimeDbContextFactory<PostgreSqlContext>
    {
        public PostgreSqlContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<PostgreSqlContext>();
            PostgreSqlEngine.Instance.Use(options, "Host=localhost;Database=design");
            return new PostgreSqlContext(options.Options);
        }
    }
}
