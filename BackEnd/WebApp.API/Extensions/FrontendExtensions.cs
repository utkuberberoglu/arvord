using App.Application.Features.Info;
using App.Domain.Options;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Serves the FrontEnd folder (plain HTML/CSS/JS, no build server) from the API's own origin.
    /// The folder is configured with "Frontend:Path" relative to the content root; when it is not
    /// configured or does not exist the API runs alone. Sources and tooling are never served.
    /// The pages are this server's own, so they call it where they came from and need no address. The server's one
    /// address (Server:Address, user decision 2026-11-05) is for the links the API writes and the phone app; a page served
    /// from anywhere else is not supported (no CORS).
    /// </summary>
    public static class FrontendExtensions
    {
        private static readonly string[] BlockedPrefixes = ["/ts", "/node_modules", "/tests"];
        private static readonly string[] BlockedFiles = ["/package.json", "/package-lock.json", "/tsconfig.json", "/CLAUDE.md"];

        /// <summary>Says once at start what to fill in when the server's address is missing or wrong.</summary>
        public static WebApplication CheckServerAddress(this WebApplication app)
        {
            var given = app.Services.GetRequiredService<IOptions<ServerOption>>().Value.Address;
            if (ServerAddress.Check(given).Problem is string problem)
                app.Logger.LogWarning("{Problem} The web pages still work; the phone app is not built without it.", problem);
            return app;
        }

        /// <summary>The frontend folder (Frontend:Path, relative to the content root); null when it is not configured.</summary>
        public static string? RootOf(IConfiguration configuration, IWebHostEnvironment environment) =>
            configuration["Frontend:Path"] is { Length: > 0 } configured && !string.IsNullOrWhiteSpace(configured)
                ? Path.GetFullPath(Path.Combine(environment.ContentRootPath, configured))
                : null;

        public static WebApplication UseFrontend(this WebApplication app)
        {
            if (RootOf(app.Configuration, app.Environment) is not string root)
                return app;

            if (!Directory.Exists(root))
            {
                app.Logger.LogWarning("Frontend path not found, serving API only: {Path}", root);
                return app;
            }

            app.Use(async (context, next) =>
            {
                if (IsBlocked(context.Request.Path))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                await next();
            });

            var provider = new PhysicalFileProvider(root);
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = provider,
                // tsc rewrites js/ in place with the same URLs; without this the browser keeps running
                // stale modules. "no-cache" still revalidates with ETag, so unchanged files cost a 304.
                OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
            });

            app.Logger.LogInformation("Serving frontend from {Path}", root);
            return app;
        }

        private static bool IsBlocked(PathString path)
        {
            foreach (var prefix in BlockedPrefixes)
            {
                if (path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return BlockedFiles.Any(file => path.Equals(file, StringComparison.OrdinalIgnoreCase));
        }
    }
}
