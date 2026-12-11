using App.Application.Features.Pages;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Page folders (App.Processes/&lt;Process&gt;/Pages/&lt;Name&gt;/ with page.config.json, page.html, page.css,
    /// page.js) under a root: on a development machine the App.Processes source folder (a saved file
    /// shows at once), elsewhere the build output, where App.Processes copies its pages. Which process
    /// and step a folder belongs to is written in its page.config.json (GUIDs); folder names are only
    /// for people and URLs. Read on each request: pages are few and small, an edit needs no restart.
    /// </summary>
    public sealed class PageFileStore(string root) : IPageStore
    {
        public const string ConfigFile = "page.config.json";

        public PageSource? Find(Guid templateId, Guid? stepId)
        {
            PageSource? fallback = null;
            foreach (var page in Pages())
            {
                if (page.Config.Process != templateId)
                    continue;
                if (stepId is not null && page.Config.Step == stepId)
                    return page;
                if (page.Config.Step is null)
                    fallback ??= page;
            }
            return fallback;
        }

        public PageSource? Exact(Guid templateId, Guid? stepId) =>
            Pages().FirstOrDefault(p => p.Config.Process == templateId && p.Config.Step == stepId);

        public string? ReadText(PageSource page, string file)
        {
            var path = Path.Combine(page.Folder, Path.GetFileName(file));
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        private IEnumerable<PageSource> Pages() => Under(root);

        /// <summary>Every page folder under a folder (the process code writer reads its own folder's this way).</summary>
        public static IEnumerable<PageSource> Under(string root)
        {
            if (!Directory.Exists(root))
                yield break;
            foreach (var config in Directory.EnumerateFiles(root, ConfigFile, SearchOption.AllDirectories))
            {
                // Pages/<Name>/page.config.json under a process folder; skip build output in the source folder.
                var parts = Path.GetRelativePath(root, config).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (parts.Contains("bin") || parts.Contains("obj") || parts.Length < 4 || parts[^3] != "Pages")
                    continue;
                if (PageConfig.Parse(File.ReadAllText(config)) is not PageConfig parsed)
                    continue;
                var folder = Path.GetDirectoryName(config)!;
                var html = Path.Combine(folder, "page.html");
                yield return new PageSource(folder, parts[^4], parts[^2], parsed,
                    File.Exists(html) ? File.ReadAllText(html) : null,
                    File.Exists(Path.Combine(folder, "page.css")),
                    File.Exists(Path.Combine(folder, "page.js")));
            }
        }
    }
}
