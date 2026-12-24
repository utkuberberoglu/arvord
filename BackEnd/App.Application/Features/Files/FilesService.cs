using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace App.Application.Features.Files
{
    /// <summary>Where file contents are kept, by their SHA-256 (infrastructure: a server folder first; Azure/S3 later).</summary>
    public interface IFileStore
    {
        /// <summary>
        /// A new content, written as it arrives (never held in memory whole); its name is known only at the end. Kept with
        /// KeepAsync, gone when disposed without it.
        /// </summary>
        IFileUpload Begin();

        /// <summary>The content to read, or null when it is not in the store.</summary>
        Stream? Open(byte[] sha256);

        /// <summary>Removes the content (no file uses it any more); nothing happens when it is not there.</summary>
        void Delete(byte[] sha256);
    }

    /// <summary>A content being written to the store (IFileStore.Begin).</summary>
    public interface IFileUpload : IAsyncDisposable
    {
        /// <summary>Where the bytes are written, in order.</summary>
        Stream Content { get; }

        /// <summary>Keeps what was written under its SHA-256 (once: the same content already there stays).</summary>
        Task KeepAsync(byte[] sha256);
    }

    /// <summary>
    /// Files nothing needs any more (infrastructure): each row goes unless something still points at it - a ticket, a
    /// process table, someone's picture - and its content goes with the last row that had it.
    /// </summary>
    public interface IFileCleanup
    {
        Task ForgetAsync(IReadOnlyCollection<Guid> fileIds);
    }

    /// <summary>
    /// Short-lived links to files (infrastructure: signed by the server). A screen that shows a file (it checked who may see
    /// it) gives its viewer such a link with the answer; the link is the right to read the file until it expires.
    /// </summary>
    public interface IFileLinks
    {
        string UrlOf(Guid fileId);

        /// <summary>The file a link (its URL, or only its token) is for, when it is signed and not expired.</summary>
        Guid? FileOf(string? link);

        /// <summary>
        /// A person's picture (user decision 2026-10-29): a signed link that does not expire - phones and browsers keep the
        /// picture - and serves the file only while it is someone's picture (a new picture is a new link).
        /// </summary>
        string PhotoUrlOf(Guid fileId);

        /// <summary>The file a picture's link (its URL, or only its token) is for, when it is signed.</summary>
        Guid? PhotoOf(string? link);
    }

    /// <summary>
    /// What a screen shows of a file without reading it: whether it is a picture (shown) or not (a card that downloads it),
    /// and its size. From the file's Files row - which never changes, so it is kept in memory once read (infrastructure:
    /// App.Persistence/Files/FileFacts). Every FileRef a screen gets carries it (FileRefJsonConverter).
    /// </summary>
    public sealed record FileFact(bool IsImage, long Size);

    public interface IFileFacts
    {
        /// <summary>The file's facts; null when there is no such file.</summary>
        FileFact? Of(Guid fileId);
    }

    /// <summary>An uploaded file as the browser gets it: put its Id in a form, show it with the link.</summary>
    public record UploadedFileDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        /// <summary>A picture: shown; anything else: a card that downloads it.</summary>
        public bool IsImage { get; set; }
        public long Size { get; set; }
    }

    /// <summary>
    /// A file's content to send: its type and name, and how long a browser may keep it. Inline: shown in the page (an
    /// image); anything else is sent as a download, so a browser never opens it as a page of this site.
    /// </summary>
    public sealed record FileContent(Stream Content, string ContentType, string Name, string ETag, bool Inline);

    public interface IFilesService
    {
        /// <summary>attachment: any file but the ones that run (a form's Files field, a chat message, a ticket); otherwise an image.</summary>
        Task<ServiceResult<UploadedFileDto>> UploadAsync(string? name, Stream content, bool attachment = false);
        Task<ServiceResult<FileContent>> OpenAsync(string token);

        /// <summary>A person's picture by its link (IFileLinks.PhotoUrlOf), while it is someone's picture.</summary>
        Task<ServiceResult<FileContent>> OpenPhotoAsync(string token);
    }

    /// <summary>
    /// Uploading and reading files (user decision 2026-10-08). Upload: a person (the caller) sends one file; its size is
    /// checked against the customer's limit, its content is kept by its SHA-256 and a Files row says what it is and who
    /// uploaded it. Its type: an image is read from its first bytes (JPEG, PNG, WebP, GIF - never SVG, which can carry
    /// script); an attachment (user decision 2026-10-15; a process form's Files field too since 2026-11-20) may be any file
    /// but the ones that run (FileTypes.Runs). A server whose disk is full says so in words (DiskFull). Reading: only with
    /// a link a screen gave (IFileLinks) - there is no other way to a file's content. A file is never versioned (a new
    /// upload is a new file) and nothing deletes one that no record refers to any more (user decision 2026-11-20).
    /// </summary>
    public sealed class FilesService(
        ICurrentUser currentUser,
        IGenericRepository<UploadedFile> fileRepository,
        IUserRepository userRepository,
        IGenericRepository<Actor> actorRepository,
        IFileStore store,
        IFileLinks links,
        IOptions<FileOption> options,
        IUnitOfWork unitOfWork) : IFilesService
    {
        public async Task<ServiceResult<UploadedFileDto>> UploadAsync(string? name, Stream content, bool attachment = false)
        {
            if (currentUser.UserId is not Guid actor || await actorRepository.GetByIdAsync(actor) is null)
                return ServiceResult<UploadedFileDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            // The file goes to the store as it is read, its SHA-256 counted on the way; only its first bytes are kept (what
            // it is). Never whole in memory (found by the memory tests, 2026-11-05: a 4 MB upload took 14 MB of the large
            // object heap).
            var max = options.Value.MaxBytes;
            await using var upload = store.Begin();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var head = new byte[FileTypes.HeadLength];
            var headLength = 0;
            var chunk = new byte[64 * 1024];
            long size = 0;
            int read;
            while ((read = await content.ReadAsync(chunk)) > 0)
            {
                size += read;
                if (size > max)
                    return ServiceResult<UploadedFileDto>.Fail(Text.Of("files.tooLarge", new { size = $"{max / 1024 / 1024.0:0.#}" }));
                if (headLength < head.Length)
                {
                    var take = Math.Min(read, head.Length - headLength);
                    Array.Copy(chunk, 0, head, headLength, take);
                    headLength += take;
                }
                hash.AppendData(chunk, 0, read);
                try
                {
                    await upload.Content.WriteAsync(chunk.AsMemory(0, read));
                }
                catch (IOException error) when (DiskFull(error))
                {
                    return ServiceResult<UploadedFileDto>.Fail(NoRoom, HttpStatusCode.InsufficientStorage);
                }
            }
            if (size == 0)
                return ServiceResult<UploadedFileDto>.Fail(Text.Of("files.empty"));
            var start = head[..headLength];
            string type;
            if (FileTypes.ImageOf(start) is string image)
                type = image;
            else if (!attachment)
                return ServiceResult<UploadedFileDto>.Fail(Text.Of("files.imagesOnly"));
            else if (FileTypes.Runs(name, start))
                return ServiceResult<UploadedFileDto>.Fail(Text.Of("files.noPrograms"));
            else
                type = FileTypes.OfName(name);

            var sha = hash.GetHashAndReset();
            try
            {
                await upload.KeepAsync(sha);
            }
            catch (IOException error) when (DiskFull(error))
            {
                return ServiceResult<UploadedFileDto>.Fail(NoRoom, HttpStatusCode.InsufficientStorage);
            }
            var file = new UploadedFile
            {
                Id = Guid.NewGuid(),
                Sha256 = sha,
                Size = size,
                Contenttype = type,
                Filename = Clean(name),
                Actorid = actor,
                Createdat = DateTime.UtcNow
            };
            await fileRepository.AddAsync(file);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<UploadedFileDto>.Success(new UploadedFileDto
            {
                Id = file.Id,
                Name = file.Filename,
                Url = links.UrlOf(file.Id),
                IsImage = FileTypes.IsImage(file.Contenttype),
                Size = file.Size
            });
        }

        private static string NoRoom => Text.Of("files.noRoom");

        // The disk (or the share) is full: Windows' ERROR_DISK_FULL / ERROR_HANDLE_DISK_FULL, ENOSPC elsewhere. The file
        // being written goes with its upload (never kept half).
        private static bool DiskFull(IOException error) =>
            (error.HResult & 0xFFFF) is 112 or 39 || error.HResult == 28;

        public async Task<ServiceResult<FileContent>> OpenAsync(string token)
        {
            var id = links.FileOf(token);
            var file = id is Guid fileId ? await fileRepository.GetByIdAsync(fileId) : null;
            var content = file is null ? null : store.Open(file.Sha256);
            if (file is null || content is null)
                return ServiceResult<FileContent>.Fail(Text.Of("files.linkExpired"), HttpStatusCode.NotFound);
            return ServiceResult<FileContent>.Success(new FileContent(content, file.Contenttype, file.Filename, Convert.ToHexString(file.Sha256),
                FileTypes.IsImage(file.Contenttype)));
        }

        public async Task<ServiceResult<FileContent>> OpenPhotoAsync(string token)
        {
            var id = links.PhotoOf(token);
            var file = id is Guid fileId && await userRepository.IsPhotoAsync(fileId) ? await fileRepository.GetByIdAsync(fileId) : null;
            var content = file is null ? null : store.Open(file.Sha256);
            if (file is null || content is null || !FileTypes.IsImage(file.Contenttype))
                return ServiceResult<FileContent>.Fail(Text.Of("files.pictureNotUsed"), HttpStatusCode.NotFound);
            return ServiceResult<FileContent>.Success(new FileContent(content, file.Contenttype, file.Filename, Convert.ToHexString(file.Sha256), Inline: true));
        }

        // The name as given, without folders; a name is only for people (the content is found by its hash).
        private static string Clean(string? name)
        {
            var plain = Path.GetFileName(name ?? string.Empty).Trim();
            if (plain.Length == 0)
                plain = "file";
            return plain.Length > 260 ? plain[^260..] : plain;
        }
    }

    /// <summary>
    /// What a file is, the one place for it. An image is known from its first bytes (never from its name or what the
    /// browser says), and only an image is shown in a page. Any other attachment keeps a type from its name, only so that
    /// the downloaded file opens in the right program - it is always sent as a download.
    /// </summary>
    public static class FileTypes
    {
        private const string Unknown = "application/octet-stream";

        // Programs and scripts (user decision 2026-10-15: every file may be attached but the ones that run).
        private static readonly HashSet<string> Running = new(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".msi", ".msp", ".msix", ".appx", ".application", ".com", ".scr", ".pif", ".cpl", ".dll", ".sys", ".drv",
            ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".jar", ".lnk",
            ".reg", ".inf", ".gadget", ".sh", ".scf", ".url"
        };

        // The usual documents and archives; anything else downloads as plain bytes.
        private static readonly Dictionary<string, string> Named = new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".doc"] = "application/msword",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xls"] = "application/vnd.ms-excel",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".ppt"] = "application/vnd.ms-powerpoint",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".odt"] = "application/vnd.oasis.opendocument.text",
            [".ods"] = "application/vnd.oasis.opendocument.spreadsheet",
            [".txt"] = "text/plain",
            [".csv"] = "text/csv",
            [".json"] = "application/json",
            [".xml"] = "application/xml",
            [".zip"] = "application/zip",
            [".7z"] = "application/x-7z-compressed",
            [".rar"] = "application/vnd.rar",
            [".mp3"] = "audio/mpeg",
            [".mp4"] = "video/mp4",
        };

        /// <summary>How many first bytes tell what a file is (ImageOf, Runs).</summary>
        public const int HeadLength = 16;

        public static string? ImageOf(byte[] head)
        {
            bool Starts(params byte[] magic) => head.Length >= magic.Length && head.AsSpan(0, magic.Length).SequenceEqual(magic);
            if (Starts(0xFF, 0xD8, 0xFF)) return "image/jpeg";
            if (Starts(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)) return "image/png";
            if (Starts(0x47, 0x49, 0x46, 0x38)) return "image/gif";
            if (head.Length >= 12 && Starts(0x52, 0x49, 0x46, 0x46) && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50) return "image/webp";
            return null;
        }

        /// <summary>Whether it is shown in a page (one of the images ImageOf knows).</summary>
        public static bool IsImage(string contentType) =>
            contentType is "image/jpeg" or "image/png" or "image/gif" or "image/webp";

        /// <summary>A program or a script: by its name, or by its content (a Windows program starts with "MZ").</summary>
        public static bool Runs(string? name, byte[] head) =>
            Running.Contains(Path.GetExtension(name ?? string.Empty)) || head is [0x4D, 0x5A, ..];

        /// <summary>The type a download gets from its name (unknown: plain bytes).</summary>
        public static string OfName(string? name) => Named.GetValueOrDefault(Path.GetExtension(name ?? string.Empty), Unknown);
    }

    /// <summary>
    /// Whether the files sent in a form may go in it: a file already in the form stays; a new one must be the sender's own
    /// upload, or come with a link the system gave them (they were shown it: e.g. an item's images chosen to change it).
    /// So nobody puts a file they were never shown into a form by its Id. A field holds at most Files:MaxPerField files.
    /// </summary>
    public interface IFileGate
    {
        Task<List<string>> CheckAsync(string fieldLabel, JsonElement submitted, JsonElement? stored, Guid actorId);
    }

    public sealed class FileGate(IGenericRepository<UploadedFile> fileRepository, IFileLinks links, IOptions<FileOption> options) : IFileGate
    {
        public async Task<List<string>> CheckAsync(string fieldLabel, JsonElement submitted, JsonElement? stored, Guid actorId)
        {
            var errors = new List<string>();
            if (submitted.ValueKind != JsonValueKind.Array)
                return errors;
            var most = options.Value.MaxPerField;
            if (submitted.GetArrayLength() > most)
                errors.Add(Text.Of("files.tooMany", new { field = fieldLabel, most }));
            var kept = Ids(stored);
            foreach (var item in submitted.EnumerateArray())
            {
                if (Id(item) is not Guid id || kept.Contains(id))
                    continue;
                var url = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("url", out var link) && link.ValueKind == JsonValueKind.String ? link.GetString() : null;
                if (links.FileOf(url) == id)
                    continue;
                var file = await fileRepository.GetByIdAsync(id);
                if (file is null || file.Actorid != actorId)
                    errors.Add(Text.Of("files.notYours", new { field = fieldLabel }));
            }
            return errors;
        }

        private static HashSet<Guid> Ids(JsonElement? value) =>
            value is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().Select(Id).OfType<Guid>().ToHashSet() : [];

        private static Guid? Id(JsonElement item) =>
            item.ValueKind == JsonValueKind.Object && item.EnumerateObject().FirstOrDefault(p => p.Name.Equals("id", StringComparison.OrdinalIgnoreCase)) is { Value.ValueKind: JsonValueKind.String } p
                && Guid.TryParse(p.Value.GetString(), out var id) ? id : null;
    }
}
