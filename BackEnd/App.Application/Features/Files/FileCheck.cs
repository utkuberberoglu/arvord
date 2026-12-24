using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using System.Diagnostics;
using System.Security.Cryptography;

namespace App.Application.Features.Files
{
    /// <summary>
    /// The answer of Administration → Files → Check files: how many files were checked, and the ones whose content is not in
    /// the file store (Missing) or is not what was uploaded (Changed - its SHA-256 differs).
    /// </summary>
    public record FileCheckDto
    {
        /// <summary>Files rows checked.</summary>
        public int Files { get; set; }
        /// <summary>Their total size, as uploaded.</summary>
        public long Bytes { get; set; }
        public int Missing { get; set; }
        public int Changed { get; set; }
        /// <summary>The files with a problem, the first FileCheck.Listed of them (Missing and Changed count them all).</summary>
        public List<FileProblemDto> Problems { get; set; } = new();
        public double Seconds { get; set; }
    }

    public record FileProblemDto
    {
        public Guid FileId { get; set; }
        public string Name { get; set; } = string.Empty;
        public long Size { get; set; }
        public DateTime UploadedAt { get; set; }
        /// <summary>The person who uploaded it; null for the product's own actors.</summary>
        public string? UploadedBy { get; set; }
        /// <summary>Missing or Changed.</summary>
        public string Problem { get; set; } = string.Empty;
    }

    public interface IFileCheck
    {
        Task<ServiceResult<FileCheckDto>> CheckAsync(CancellationToken cancellation);
    }

    /// <summary>
    /// Checks every file the product keeps (user decision 2026-11-20; on demand, administrators only - nothing runs it by
    /// itself): its content is in the store and its SHA-256 is the one it was uploaded with. It only reads and says - it
    /// never deletes or mends anything. The rows are read in pages, each content is read as a stream and checked once
    /// however many rows share it (only a 16-byte key per content is kept), so a large store never fills the memory.
    /// </summary>
    public sealed class FileCheck(IGenericRepository<UploadedFile> fileRepository, IUserRepository userRepository, IFileStore store) : IFileCheck
    {
        /// <summary>How many problem files the answer lists.</summary>
        public const int Listed = 100;

        private const int Page = 500;

        public async Task<ServiceResult<FileCheckDto>> CheckAsync(CancellationToken cancellation)
        {
            var clock = Stopwatch.StartNew();
            var answer = new FileCheckDto();
            var verdicts = new Dictionary<Guid, string?>(); // content -> its problem (null: fine)
            var listed = new List<(UploadedFile File, string Problem)>();
            for (var skip = 0; ; skip += Page)
            {
                var rows = fileRepository.Where(f => true).OrderBy(f => f.Id).Skip(skip).Take(Page).ToList();
                foreach (var row in rows)
                {
                    cancellation.ThrowIfCancellationRequested();
                    answer.Files++;
                    answer.Bytes += row.Size;
                    var key = new Guid(row.Sha256.AsSpan(0, 16));
                    if (!verdicts.TryGetValue(key, out var problem))
                        verdicts[key] = problem = await ProblemOfAsync(row.Sha256, cancellation);
                    if (problem is null)
                        continue;
                    if (problem == "Missing")
                        answer.Missing++;
                    else
                        answer.Changed++;
                    if (listed.Count < Listed)
                        listed.Add((row, problem));
                }
                if (rows.Count < Page)
                    break;
            }

            var people = listed.Select(p => p.File.Actorid).Distinct().ToList();
            var names = userRepository.Where(u => people.Contains(u.Id))
                .Select(u => new { u.Id, Name = u.Firstname + " " + u.Lastname })
                .ToDictionary(u => u.Id, u => u.Name);
            answer.Problems = listed.Select(p => new FileProblemDto
            {
                FileId = p.File.Id,
                Name = p.File.Filename,
                Size = p.File.Size,
                UploadedAt = p.File.Createdat,
                UploadedBy = names.GetValueOrDefault(p.File.Actorid),
                Problem = p.Problem
            }).ToList();
            answer.Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1);
            return ServiceResult<FileCheckDto>.Success(answer);
        }

        private async Task<string?> ProblemOfAsync(byte[] sha256, CancellationToken cancellation)
        {
            Stream? content;
            try
            {
                content = store.Open(sha256);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return "Missing"; // there but not readable: as good as not there
            }
            if (content is null)
                return "Missing";
            await using (content)
            {
                try
                {
                    return (await SHA256.HashDataAsync(content, cancellation)).AsSpan().SequenceEqual(sha256) ? null : "Changed";
                }
                catch (IOException)
                {
                    return "Missing";
                }
            }
        }
    }
}
