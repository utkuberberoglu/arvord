using App.Application.Features.Info;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The installed version, read once: version.txt beside the API (release/publish-server.ps1 puts it there), or
    /// release/version.txt above it (the repository's, or the package's: an install keeps the layout); "development" without either.
    /// </summary>
    public sealed class ProductVersion(IWebHostEnvironment environment) : IProductVersion
    {
        private readonly Lazy<string> current = new(() => Read(environment.ContentRootPath));

        public string Current => current.Value;

        private static string Read(string root)
        {
            var places = new List<string> { Path.Combine(root, "version.txt") };
            for (var folder = new DirectoryInfo(root); folder is not null && places.Count < 5; folder = folder.Parent)
                places.Add(Path.Combine(folder.FullName, "release", "version.txt"));
            var file = places.FirstOrDefault(File.Exists);
            // The package writes it with PowerShell 5's UTF-8, which starts with a BOM.
            return file is null ? "development" : File.ReadAllText(file).Trim('﻿', ' ', '\r', '\n', '\t') is { Length: > 0 } text ? text : "development";
        }
    }
}
