using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace App.Persistence.Engines.SqlServer
{
    /// <summary>AppDbContext on SQL Server. Its migrations (Migrations/ next to it) are generated from the one model.</summary>
    public sealed class SqlServerContext(DbContextOptions<SqlServerContext> options) : AppDbContext(options, SqlServerEngine.Instance);

    /// <summary>For dotnet ef (migrations add): the model alone; it connects to no database.</summary>
    public sealed class SqlServerContextFactory : IDesignTimeDbContextFactory<SqlServerContext>
    {
        public SqlServerContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<SqlServerContext>();
            SqlServerEngine.Instance.Use(options, "Server=.;Database=Design;Integrated Security=True");
            return new SqlServerContext(options.Options);
        }
    }
}
