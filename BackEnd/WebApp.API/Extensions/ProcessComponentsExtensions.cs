using System.Text.RegularExpressions;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Serves the browser files of process code (README decision 7), and nothing else of the project:
    ///   GET /processes/components/{name}.js        -> App.Processes/&lt;Process&gt;/Components/{name}.js
    ///   GET /processes/pages/{process}/{page}/page.css | page.js -> App.Processes/{process}/Pages/{page}/…
    ///   GET /processes/styles/{folder}/{name}.css  -> App.Processes/{folder}/Styles/{name}.css (SDK 1.17: a stylesheet
    ///       a module's - or a process's - pages share; a page.css takes it with
    ///       @import url("/processes/styles/Inventory/trade.css"); - the address from the root, so a saved version's page
    ///       style, served from elsewhere, finds it too)
    /// Names must match strict patterns (a custom element name; plain folder names), so no path can
    /// leave those folders. On a development machine it reads the source folder (an edit shows at
    /// once), elsewhere the build output.
    /// </summary>
    public static partial class ProcessComponentsExtensions
    {
        public static WebApplication MapProcessComponents(this WebApplication app, string root)
        {
            app.MapGet("/processes/components/{name}.js", (string name, HttpContext context) =>
            {
                if (!ElementName().IsMatch(name) || !Directory.Exists(root))
                    return Results.NotFound();
                var file = Directory.EnumerateFiles(root, $"{name}.js", SearchOption.AllDirectories)
                    .FirstOrDefault(f =>
                    {
                        var parts = Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        return parts.Length >= 2 && parts[^2] == "Components" && !parts.Contains("bin") && !parts.Contains("obj");
                    });
                return Serve(file, "text/javascript", context);
            }).AllowAnonymous(); // code and styles a page loads by itself (no access token on a script tag)

            app.MapGet("/processes/pages/{process}/{page}/{file}", (string process, string page, string file, HttpContext context) =>
            {
                var type = file switch { "page.css" => "text/css", "page.js" => "text/javascript", _ => null };
                if (type is null || !FolderName().IsMatch(process) || !FolderName().IsMatch(page))
                    return Results.NotFound();
                return Serve(Path.Combine(root, process, "Pages", page, file), type, context);
            }).AllowAnonymous(); // code and styles a page loads by itself (no access token on a script tag)

            app.MapGet("/processes/styles/{folder}/{file}", (string folder, string file, HttpContext context) =>
            {
                if (!FolderName().IsMatch(folder) || !StyleName().IsMatch(file))
                    return Results.NotFound();
                return Serve(Path.Combine(root, folder, "Styles", file), "text/css", context);
            }).AllowAnonymous(); // a stylesheet a page's style imports by itself (no access token on an @import)
            return app;
        }

        private static IResult Serve(string? file, string contentType, HttpContext context)
        {
            if (file is null || !File.Exists(file))
                return Results.NotFound();
            context.Response.Headers.CacheControl = "no-cache";
            return Results.File(file, contentType);
        }

        [GeneratedRegex("^[a-z][a-z0-9]*-[a-z0-9-]+$")]
        private static partial Regex ElementName();

        [GeneratedRegex("^[A-Za-z0-9_-]+$")]
        private static partial Regex FolderName();

        [GeneratedRegex("^[A-Za-z0-9_-]+\\.css$")]
        private static partial Regex StyleName();
    }
}
