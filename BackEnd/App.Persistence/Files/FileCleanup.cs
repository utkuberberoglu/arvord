using App.Application.Features.Files;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data.Common;

namespace App.Persistence.Files
{
    /// <summary>
    /// Files nothing needs any more (chat retention, a replaced picture): each row goes unless something still points at
    /// it - a ticket, a process table, someone's picture - and its content goes with the last row that had it.
    /// </summary>
    public sealed class FileCleanup(AppDbContext db, IFileStore store, ILogger<FileCleanup> logger) : IFileCleanup
    {
        public async Task ForgetAsync(IReadOnlyCollection<Guid> fileIds)
        {
            foreach (var id in fileIds)
            {
                var sha256 = await db.Files.Where(f => f.Id == id).Select(f => f.Sha256).FirstOrDefaultAsync();
                if (sha256 is null)
                    continue;
                try
                {
                    await db.Files.Where(f => f.Id == id).ExecuteDeleteAsync();
                }
                catch (DbException)
                {
                    continue; // something else still points at it: it stays
                }
                if (await db.Files.AnyAsync(f => f.Sha256 == sha256))
                    continue; // the same content is kept once, for another file too
                try
                {
                    store.Delete(sha256);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(error, "The content of file {FileId} could not be deleted from the file store.", id);
                }
            }
        }
    }
}
