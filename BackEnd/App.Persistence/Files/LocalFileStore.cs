using App.Application.Features.Files;

namespace App.Persistence.Files
{
    /// <summary>
    /// File contents in a folder on the server (the customer's Files:Path; several servers: a shared folder), each under its
    /// SHA-256 in hex, in a sub-folder of its first two characters (no folder gets too many files). Written as it arrives to
    /// a temporary name in the same folder (so the move is one step) and moved when its name is known, so a half-written
    /// file is never read. Back the folder up with the database.
    /// </summary>
    public sealed class LocalFileStore(string root) : IFileStore
    {
        public IFileUpload Begin()
        {
            var incoming = Path.Combine(root, "incoming");
            Directory.CreateDirectory(incoming);
            return new Upload(this, Path.Combine(incoming, Guid.NewGuid().ToString("N") + ".tmp"));
        }

        private sealed class Upload(LocalFileStore store, string temporary) : IFileUpload
        {
            private readonly FileStream file = new(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous);
            private bool closed;

            public Stream Content => file;

            public async Task KeepAsync(byte[] sha256)
            {
                await CloseAsync();
                var path = store.PathOf(sha256);
                if (File.Exists(path))
                    return; // the same content is kept once (the temporary goes on dispose)
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                try
                {
                    File.Move(temporary, path);
                }
                catch (IOException) when (File.Exists(path))
                {
                    // written meanwhile by another upload of the same content
                }
            }

            public async ValueTask DisposeAsync()
            {
                await CloseAsync();
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }

            private async Task CloseAsync()
            {
                if (closed)
                    return;
                closed = true;
                await file.DisposeAsync();
            }
        }

        public Stream? Open(byte[] sha256)
        {
            var path = PathOf(sha256);
            return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
        }

        public void Delete(byte[] sha256)
        {
            var path = PathOf(sha256);
            if (File.Exists(path))
                File.Delete(path);
        }

        private string PathOf(byte[] sha256)
        {
            var name = Convert.ToHexString(sha256).ToLowerInvariant();
            return Path.Combine(root, name[..2], name);
        }
    }
}
