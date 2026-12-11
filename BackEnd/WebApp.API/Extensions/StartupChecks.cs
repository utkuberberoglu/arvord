using App.Application.Features.Access;
using App.Application.Features.Versions;
using App.Application.Features.Search;
using App.Application.Features.Processes;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A half-upgraded system must not run silently (README decision 8): the database itself is brought up to date before
    /// this (DatabaseSetup); here the API loads the process code, logging every problem, and makes the process data tables
    /// (process schema). It still starts, so an administrator can see the problem; broken processes stay unavailable.
    /// </summary>
    public static class StartupChecks
    {
        public static WebApplication RunStartupChecks(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("StartupChecks");

            // Loading the catalog reads the process code and logs its problems (see ProcessCatalog).
            // The permission codes the code knows must have their general rule in the database (the Baseline migration's
            // rows, Engines/BaselineSql.cs, or a later migration); a missing one would quietly be "nobody".
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var stored = db.Permissions.Where(p => p.Templateworkflowid == null && p.Projectid == null).Select(p => p.Code).ToHashSet();
                foreach (var missing in PermissionCatalog.All.Select(p => p.Code).Where(code => !stored.Contains(code)))
                    logger.LogError("Permission \"{Code}\" has no rule in the database (Permissions); the migrations should have made it.", missing);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not read the permission rules (Permissions).");
            }

            var catalog = scope.ServiceProvider.GetRequiredService<IProcessCatalog>();
            logger.LogInformation("Process code: {Count} process(es) found.", catalog.Processes.Count);

            // Process data models (SDK 1.2): missing tables and columns in the process schema are made now,
            // in every environment - only added, never dropped or changed. Each change is logged here.
            try
            {
                var store = scope.ServiceProvider.GetRequiredService<IProcessDataStore>();
                foreach (var line in store.EnsureTablesAsync(catalog.Modules, catalog.Processes).GetAwaiter().GetResult())
                    logger.LogWarning("Process data: {Change}", line);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not make the process data tables (process schema); processes using them will fail.");
            }

            // Live processes from before versions get their v1 once (chosen: new requests start on it).
            try
            {
                foreach (var name in scope.ServiceProvider.GetRequiredService<IDesignVersions>().EnsureFirstVersionsAsync().GetAwaiter().GetResult())
                    logger.LogWarning("Versions: \"{Process}\" had no version; v1 made from its current design and chosen.", name);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not make the first versions of live processes.");
            }

            // Search needs its full-text index (DatabaseSetup makes it when the database can have it); without it the search screen says so.
            var reason = scope.ServiceProvider.GetRequiredService<IArchiveSearch>().UnavailableReasonAsync().GetAwaiter().GetResult();
            if (reason is not null)
                logger.LogWarning("Search: {Reason}", reason);
            return app;
        }
    }
}
