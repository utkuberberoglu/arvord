using App.Persistence.Calendar;
using App.Persistence.Engines;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The API makes its database and keeps it up to date itself (user decision 2026-11-02; no sqlcmd or psql for the
    /// customer). At start, before anything reads it: the engine checks it can run on it (an older SQL Server database is
    /// taken over once, PostgreSQL must be 18 or later); the migrations not applied yet are applied (each database has its
    /// own, generated from the one model, Engines/&lt;Name&gt;/Migrations); the company's business calendar and its settings
    /// are made if missing (the first administrator comes from the setup page: SetupCode). A failure stops the start - a database half upgraded must not be used. Then the
    /// search index is made if it can be (without it only the search screen is off).
    /// </summary>
    public static class DatabaseSetup
    {
        public static WebApplication UpgradeDatabase(this WebApplication app)
        {
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Database");
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var engine = scope.ServiceProvider.GetRequiredService<DatabaseEngine>();
            try
            {
                engine.BeforeMigrations(db, logger);
                var pending = db.Database.GetPendingMigrations().ToList();
                if (pending.Count > 0)
                {
                    logger.LogWarning("Database ({Engine}): applying {Count} migration(s): {Names}.", engine.Name, pending.Count, string.Join(", ", pending));
                    db.Database.Migrate();
                }
                CompanyCalendar.Ensure(db, logger);
                App.Persistence.Settings.CompanySettingsSetup.Ensure(db, logger);
            }
            catch (Exception error)
            {
                logger.LogCritical(error, "Database ({Engine}): it could not be made or brought up to date, so the API does not start. "
                    + "Check Database:Engine and ConnectionStrings:Database in appsettings.json and the message above.", engine.Name);
                throw;
            }
            try
            {
                engine.EnsureSearch(db, logger);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Search: the full-text index could not be made; the search screen stays off.");
            }
            return app;
        }
    }
}
