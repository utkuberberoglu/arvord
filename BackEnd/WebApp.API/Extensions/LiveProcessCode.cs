using App.Application.Features.Processes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Channels;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The process code on a development machine runs as it is saved: when a C# file or a data migration
    /// in App.Processes changes (the designer wrote it, or someone saved it in an editor), the whole process
    /// code is compiled in memory and the core switches to it (IProcessCatalog.Use) - no restart. If the
    /// code does not compile, the last working code keeps running and the errors are shown on the
    /// process's screens (IProcessCodeState). Elsewhere (a customer's server) the built assembly runs, as
    /// before. One place: the files it watches, how it compiles, what is pending.
    /// </summary>
    public sealed partial class LiveProcessCode(
        string root,
        Assembly built,
        IProcessCatalog catalog,
        IServiceScopeFactory scopes,
        ILogger<LiveProcessCode> logger) : BackgroundService, IProcessCodeState
    {
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400); // a save writes several files

        // The code running now: files written after this moment are not running yet.
        private DateTime runningSinceUtc = File.GetLastWriteTimeUtc(built.Location);
        // The code files the running code was built from (at start: the files there then): one deleted since is a change not running
        // yet either - the running code holds what it said until the next compile (a condition removed: the path still decides).
        private IReadOnlySet<string> builtFrom = new HashSet<string>();
        private IReadOnlyList<string> errors = [];
        private readonly Channel<bool> changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

        // ---- What the screens see ------------------------------------------------------------------

        public IReadOnlyList<string> PendingFor(Guid templateId)
        {
            var since = runningSinceUtc;
            if (FolderOf(templateId) is not string folder)
                return [];
            var deleted = builtFrom.Where(f => f.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !File.Exists(f))
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(f => App.Application.Texts.Text.Of("processCode.fileDeleted", new { file = Shown(f) }));
            return CodeFiles(folder).Where(f => File.GetLastWriteTimeUtc(f) > since)
                .OrderBy(File.GetLastWriteTimeUtc).Select(Shown)
                .Concat(deleted)
                .ToList();
        }

        // All process code is one assembly: an error in any process's files stops every change from
        // running, so every process's screens show it.
        public IReadOnlyList<string> ErrorsFor(Guid templateId) => errors;

        // ---- Watching and compiling ----------------------------------------------------------------

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!Directory.Exists(root))
                return;
            builtFrom = AllCodeFiles(root).ToHashSet(StringComparer.OrdinalIgnoreCase);
            using var watcher = new FileSystemWatcher(root) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName };
            FileSystemEventHandler changed = (_, e) => Changed(e.FullPath);
            watcher.Changed += changed;
            watcher.Created += changed;
            watcher.Deleted += changed;
            watcher.Renamed += (_, e) => { Changed(e.FullPath); Changed(e.OldFullPath); };
            watcher.EnableRaisingEvents = true;

            // Code saved while the API was down runs at once.
            if (Directory.Exists(root) && Directory.EnumerateDirectories(root).Where(IsProcessFolder).SelectMany(CodeFiles).Any(f => File.GetLastWriteTimeUtc(f) > runningSinceUtc))
                changes.Writer.TryWrite(true);

            try
            {
                await foreach (var _ in changes.Reader.ReadAllAsync(stoppingToken))
                {
                    await Task.Delay(Quiet, stoppingToken);
                    while (changes.Reader.TryRead(out var __)) { } // the rest of the same save
                    try
                    {
                        await CompileAsync();
                    }
                    catch (Exception exception)
                    {
                        logger.LogError(exception, "Process code could not be compiled.");
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The API is stopping: the end of watching, not an error.
            }
        }

        private void Changed(string path)
        {
            var relative = Path.GetRelativePath(root, path);
            if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) is var parts && (parts.Contains("bin") || parts.Contains("obj")))
                return;
            if (IsCode(path) || !Path.HasExtension(path)) // a file, or a folder (renamed, deleted)
                changes.Writer.TryWrite(true);
        }

        private async Task CompileAsync()
        {
            var started = DateTime.UtcNow;
            var files = AllCodeFiles(root);
            var parse = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
            var trees = files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .Select(f => CSharpSyntaxTree.ParseText(SourceText.From(File.ReadAllText(f), Encoding.UTF8), parse, f))
                .Append(CSharpSyntaxTree.ParseText(SourceText.From(ImplicitUsings, Encoding.UTF8), parse, Path.Combine(root, "GlobalUsings.g.cs")))
                .ToList();
            // Migrations travel inside the assembly, named as the build names them (App.Processes.<Folder>.Migrations.<file>).
            var resources = files.Where(f => f.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                .Select(f => new ResourceDescription(
                    "App.Processes." + Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '.').Replace(Path.AltDirectorySeparatorChar, '.'),
                    () => File.OpenRead(f), isPublic: true))
                .ToList();

            var compilation = CSharpCompilation.Create("App.Processes", trees, References(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            using var image = new MemoryStream();
            using var symbols = new MemoryStream();
            var result = compilation.Emit(image, symbols, manifestResources: resources);
            if (!result.Success)
            {
                errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Take(20).Select(Describe).ToList();
                logger.LogWarning("Process code has {Count} error(s); the last working code keeps running. First: {Error}", errors.Count, errors[0]);
                return;
            }

            image.Position = 0;
            symbols.Position = 0;
            var assembly = new ProcessCodeContext().LoadFromStream(image, symbols);
            catalog.Use(assembly);
            runningSinceUtc = started;
            builtFrom = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
            errors = [];
            logger.LogInformation("Process code compiled and running: {Count} process(es).", catalog.Processes.Count);

            // New data models and migrations take effect as at start-up (only added, never dropped).
            using var scope = scopes.CreateScope();
            foreach (var line in await scope.ServiceProvider.GetRequiredService<IProcessDataStore>().EnsureTablesAsync(catalog.Modules, catalog.Processes))
                logger.LogWarning("Process data: {Change}", line);
        }

        // "<Process>/Fields/<File>.cs(12): ; expected"
        private string Describe(Diagnostic diagnostic)
        {
            var span = diagnostic.Location.GetLineSpan();
            return string.IsNullOrEmpty(span.Path)
                ? diagnostic.GetMessage()
                : $"{Shown(span.Path)}({span.StartLinePosition.Line + 1}): {diagnostic.GetMessage()}";
        }

        // What process code may use: the .NET framework the API runs on and App.Sdk (the core's own copy,
        // so the attributes the core looks for are the same types). Never the built App.Processes. (ModelUses compiles with it too.)
        internal static List<MetadataReference> References() =>
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
                .ToList();

        // The project's ImplicitUsings (App.Processes.csproj), which a build writes into obj/.
        internal const string ImplicitUsings = """
            global using global::System;
            global using global::System.Collections.Generic;
            global using global::System.IO;
            global using global::System.Linq;
            global using global::System.Net.Http;
            global using global::System.Threading;
            global using global::System.Threading.Tasks;
            """;

        /// <summary>Each compiled version in its own context; App.Sdk and the framework come from the API's.</summary>
        private sealed class ProcessCodeContext() : AssemblyLoadContext(isCollectible: true)
        {
            protected override Assembly? Load(AssemblyName assemblyName) => null;
        }

        // ---- The source folder -----------------------------------------------------------------------

        private static bool IsProcessFolder(string folder) => Path.GetFileName(folder) is not ("bin" or "obj");

        // Every file the process code is compiled from: each process folder's code and migrations, and the root's own C# files.
        private static List<string> AllCodeFiles(string root) =>
            Directory.EnumerateDirectories(root).Where(IsProcessFolder).SelectMany(CodeFiles)
                .Concat(Directory.EnumerateFiles(root, "*.cs", SearchOption.TopDirectoryOnly))
                .ToList();

        private static IEnumerable<string> CodeFiles(string folder) =>
            Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories).Where(IsCode);

        private static bool IsCode(string file) =>
            file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            || (file.EndsWith(".sql", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(Path.GetDirectoryName(file)) == "Migrations");

        // A process folder belongs to the template its process class names: [Process("<template guid>")].
        private string? FolderOf(Guid templateId) =>
            Directory.Exists(root)
                ? Directory.EnumerateDirectories(root).Where(IsProcessFolder).FirstOrDefault(folder =>
                    Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                        .Any(f => ProcessAttribute().Matches(File.ReadAllText(f))
                            .Any(m => Guid.TryParse(m.Groups[1].Value, out var id) && id == templateId)))
                : null;

        private string Shown(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

        [GeneratedRegex(@"\[Process\(\s*""([^""]+)""")]
        private static partial Regex ProcessAttribute();
    }
}
