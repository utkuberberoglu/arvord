using App.Application.Features.Files;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;

namespace App.Persistence.Files
{
    /// <summary>
    /// A file's facts for the screens (IFileFacts): read from its Files row once, then kept in memory - a Files row is
    /// written once and never changed, so what is kept never goes stale. At most Most files are kept; past that the memory
    /// starts again (the next screens read them again), so it never grows without end.
    /// </summary>
    public sealed class FileFacts(IServiceScopeFactory scopes) : IFileFacts
    {
        private const int Most = 20_000;
        private readonly ConcurrentDictionary<Guid, FileFact> known = new();

        public FileFact? Of(Guid fileId)
        {
            if (known.TryGetValue(fileId, out var fact))
                return fact;
            using var scope = scopes.CreateScope();
            var row = scope.ServiceProvider.GetRequiredService<AppDbContext>().Files.AsNoTracking()
                .Where(f => f.Id == fileId)
                .Select(f => new { f.Contenttype, f.Size })
                .FirstOrDefault();
            if (row is null)
                return null;
            if (known.Count >= Most)
                known.Clear();
            return known[fileId] = new FileFact(FileTypes.IsImage(row.Contenttype), row.Size);
        }
    }
}
