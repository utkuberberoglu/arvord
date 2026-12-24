using ArvordAI.Protocol;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArvordAI
{
    /// <summary>
    /// The model program: Ollama (MIT), a fixed version from its own GitHub releases, used only when its SHA-256 is the one
    /// here (user decision 2026-11-07). A version changes here with its digests - the release asset's "digest" on GitHub.
    /// The main archive holds the program and NVIDIA's libraries (AMD's Vulkan path too); an AMD card also gets the ROCm one.
    /// </summary>
    internal static class OllamaRelease
    {
        public const string Version = "0.40.11";   // 2026-10-24
        public static readonly (string File, string Sha256) Main =
            ("ollama-windows-amd64.zip", "bda4a493ba8a7c24d57263cd843cd68cee84f44aed4299eeed532acad7eda12a");
        public static readonly (string File, string Sha256) Rocm =
            ("ollama-windows-amd64-rocm.zip", "0b59b01491c47e9e6ffe9a15b3a24c929bc5a102413970cffd5f0fab420f34d3");
        /// <summary>Free disk it needs: the archive while it is unpacked and the program (Ollama's own guide: 4 GB).</summary>
        public const double NeedsGb = 6;

        public static string Folder => Path.Combine(Places.Ollama, Version);
        public static string Exe => Path.Combine(Folder, "ollama.exe");
        private static string Ready => Path.Combine(Folder, ".ready");
        public static bool IsThere => File.Exists(Exe) && File.Exists(Ready);
        public static string UrlOf(string file) => $"https://github.com/ollama/ollama/releases/download/v{Version}/{file}";

        /// <summary>
        /// Gets the program if it is not there: downloads (resuming a broken download), checks, unpacks into its folder.
        /// An archive put into Downloads by hand (a computer without internet) is used when its SHA-256 matches.
        /// </summary>
        public static async Task EnsureAsync(HttpClient http, Action<long, long> progress, CancellationToken cancellation)
        {
            if (IsThere)
                return;
            if (MachineInfo.DiskFreeGb() < NeedsGb)
                throw new IOException(Texts.Of("diskForProgram", new { size = NeedsGb.ToString("0"), drive = Path.GetPathRoot(Places.Data) }));
            var archives = MachineInfo.HasAmdGraphics() ? new[] { Main, Rocm } : new[] { Main };
            Directory.CreateDirectory(Places.Downloads);
            foreach (var (file, sha) in archives)
                await Download.FileAsync(http, UrlOf(file), Path.Combine(Places.Downloads, file), sha, progress, cancellation);

            var unpacking = Folder + ".unpacking";
            if (Directory.Exists(unpacking))
                Directory.Delete(unpacking, recursive: true);
            foreach (var (file, _) in archives)
                ZipFile.ExtractToDirectory(Path.Combine(Places.Downloads, file), unpacking, overwriteFiles: true);
            if (!File.Exists(Path.Combine(unpacking, "ollama.exe")))
                throw new IOException(Texts.Of("archiveNoExe"));
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, recursive: true);
            Directory.Move(unpacking, Folder);
            File.WriteAllText(Ready, Version);
            foreach (var (file, _) in archives)
                File.Delete(Path.Combine(Places.Downloads, file));
            // Older versions' folders go.
            foreach (var old in Directory.GetDirectories(Places.Ollama).Where(d => !string.Equals(d, Folder, StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    Directory.Delete(old, recursive: true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Log.Write($"An older model program was not deleted ({old}): {e.Message}");
                }
            }
        }
    }

    /// <summary>A file downloaded in pieces that survive a broken connection, used only when its SHA-256 is the one expected.</summary>
    internal static class Download
    {
        private static readonly TimeSpan TellEvery = TimeSpan.FromSeconds(1);

        public static async Task FileAsync(HttpClient http, string url, string target, string sha256, Action<long, long> progress,
            CancellationToken cancellation)
        {
            if (File.Exists(target) && await Sha256Of(target, cancellation) == sha256)
                return;
            var part = target + ".part";
            var have = File.Exists(part) ? new FileInfo(part).Length : 0;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (have > 0)
                request.Headers.Range = new RangeHeaderValue(have, null);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
            if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent)
                have = 0; // the server starts again from the beginning
            response.EnsureSuccessStatusCode();
            var total = have + (response.Content.Headers.ContentLength ?? 0);
            await using (var input = await response.Content.ReadAsStreamAsync(cancellation))
            await using (var output = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[1024 * 1024];
                var told = DateTime.MinValue;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellation)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
                    have += read;
                    if (DateTime.UtcNow - told >= TellEvery)
                    {
                        told = DateTime.UtcNow;
                        progress(have, total);
                    }
                }
            }
            progress(have, total);
            if (await Sha256Of(part, cancellation) != sha256)
            {
                File.Delete(part);
                throw new IOException(Texts.Of("downloadDamaged", new { file = Path.GetFileName(target) }));
            }
            File.Move(part, target, overwrite: true);
        }

        public static async Task<string> Sha256Of(string file, CancellationToken cancellation)
        {
            await using var stream = File.OpenRead(file);
            return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellation));
        }
    }

    /// <summary>
    /// Ollama's server, run by the service: on 127.0.0.1 and a free port only (nothing outside the computer reaches it), its
    /// models in the app's own folder, its output in the app's logs. A Windows job object ends it with the service, even
    /// when the service is ended by force.
    /// </summary>
    internal sealed class OllamaRunner : IDisposable
    {
        private readonly JobObject job = new();
        private Process? process;

        public Uri Address { get; private set; } = new("http://127.0.0.1:11434/");
        public bool Running => process is { HasExited: false };
        public string LogFile => Path.Combine(Places.Logs, $"ollama-{DateTime.Now:yyyy-MM-dd}.log");

        public async Task StartAsync(OllamaClient client, CancellationToken cancellation)
        {
            Stop();
            var port = FreePort();
            Address = new Uri($"http://127.0.0.1:{port}/");
            Directory.CreateDirectory(Places.Models);
            Directory.CreateDirectory(Places.Logs);
            var start = new ProcessStartInfo(OllamaRelease.Exe, "serve")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = OllamaRelease.Folder
            };
            start.Environment["OLLAMA_HOST"] = $"127.0.0.1:{port}";
            start.Environment["OLLAMA_MODELS"] = Places.Models;
            start.Environment["OLLAMA_KEEP_ALIVE"] = "-1"; // the chosen model stays loaded; the agent unloads it when switched off
            process = Process.Start(start) ?? throw new IOException(Texts.Of("programDidNotStart"));
            job.Add(process);
            var log = LogFile;
            process.OutputDataReceived += (_, line) => Append(log, line.Data);
            process.ErrorDataReceived += (_, line) => Append(log, line.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            client.Use(Address);
            for (var tries = 0; tries < 60; tries++)
            {
                if (process.HasExited)
                    throw new IOException(Texts.Of("programStoppedAtStart", new { tail = Log.Tail(log, 3) }));
                if (await client.VersionAsync(cancellation) is not null)
                    return;
                await Task.Delay(TimeSpan.FromSeconds(1), cancellation);
            }
            throw new IOException(Texts.Of("programNoAnswer"));
        }

        public void Stop()
        {
            try
            {
                if (process is { HasExited: false })
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception)
            {
                Log.Write($"The model program did not stop: {e.Message}");
            }
            process?.Dispose();
            process = null;
        }

        public void Dispose()
        {
            Stop();
            job.Dispose();
        }

        private static readonly Lock LogGate = new();

        private static void Append(string file, string? line)
        {
            if (string.IsNullOrEmpty(line))
                return;
            try
            {
                lock (LogGate)
                    File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a line of its output is lost; the work goes on
            }
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }

    /// <summary>Ollama's own API (on 127.0.0.1): its version, its models, downloading one, loading one, answering.</summary>
    internal sealed class OllamaClient(HttpClient http)
    {
        private const double Gb = 1024d * 1024 * 1024;
        private const double Temperature = 0.3;
        private Uri address = new("http://127.0.0.1:11434/");
        // Whether the running model takes "think": false (a model that cannot think may refuse the field).
        private bool sendThink = true;

        public void Use(Uri at) => address = at;

        /// <summary>Its version; null when it does not answer within a few seconds.</summary>
        public async Task<string?> VersionAsync(CancellationToken cancellation)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            limit.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                var answer = await http.GetFromJsonAsync<JsonObject>(new Uri(address, "api/version"), limit.Token);
                return answer?["version"]?.GetValue<string>();
            }
            catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException
                || (e is OperationCanceledException && !cancellation.IsCancellationRequested))
            {
                return null;
            }
        }

        public async Task<List<MachineModel>> ModelsAsync(CancellationToken cancellation)
        {
            var answer = await http.GetFromJsonAsync<JsonObject>(new Uri(address, "api/tags"), cancellation);
            return (answer?["models"]?.AsArray() ?? [])
                .Select(m => new MachineModel(m?["name"]?.GetValue<string>() ?? "?", Math.Round((m?["size"]?.GetValue<long>() ?? 0) / Gb, 1)))
                .ToList();
        }

        /// <summary>Downloads a model; progress is the whole model's (the parts it is made of, together).</summary>
        public async Task PullAsync(string model, Action<long, long> progress, CancellationToken cancellation)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/pull"))
            {
                Content = JsonContent.Create(new { model, stream = true })
            };
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
            await FailIfRefused(response, cancellation);
            var totals = new Dictionary<string, long>();
            var done = new Dictionary<string, long>();
            var told = DateTime.MinValue;
            await foreach (var line in Lines(response, cancellation))
            {
                if (line["error"]?.GetValue<string>() is string error)
                    throw new IOException(Sentence(error));
                if (line["digest"]?.GetValue<string>() is string digest && line["total"] is not null)
                {
                    totals[digest] = line["total"]!.GetValue<long>();
                    done[digest] = line["completed"]?.GetValue<long>() ?? 0;
                    if (DateTime.UtcNow - told >= TimeSpan.FromSeconds(1))
                    {
                        told = DateTime.UtcNow;
                        progress(done.Values.Sum(), totals.Values.Sum());
                    }
                }
            }
        }

        /// <summary>Loads the model and keeps it loaded (an empty request does it), or (keep false) unloads it.</summary>
        public async Task LoadAsync(string model, bool keep, int contextTokens, CancellationToken cancellation)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/generate"))
            {
                Content = JsonContent.Create(new { model, keep_alive = keep ? -1 : 0, options = new { num_ctx = contextTokens } })
            };
            using var response = await http.SendAsync(request, cancellation);
            await FailIfRefused(response, cancellation);
        }

        public async Task DeleteAsync(string model, CancellationToken cancellation)
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri(address, "api/delete"))
            {
                Content = JsonContent.Create(new { model })
            };
            using var response = await http.SendAsync(request, cancellation);
            await FailIfRefused(response, cancellation);
        }

        /// <summary>
        /// One answer: the words as they are written go to onText (thinking left out), and at the end how fast it wrote
        /// (tokens a second). A model that thinks is told not to - on a processor thinking takes minutes.
        /// </summary>
        public async Task<double?> AnswerAsync(string model, MachineAsk ask, Action<string> onText, CancellationToken cancellation)
        {
            var (response, request) = await SendChatAsync(model, ask, sendThink, cancellation);
            if (response.StatusCode == HttpStatusCode.BadRequest && sendThink)
            {
                var body = await response.Content.ReadAsStringAsync(cancellation);
                response.Dispose();
                request.Dispose();
                if (!body.Contains("think", StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Sentence(body));
                sendThink = false; // this model takes no "think": asked again without it
                (response, request) = await SendChatAsync(model, ask, false, cancellation);
            }
            using (request)
            using (response)
            {
                await FailIfRefused(response, cancellation);
                var thinking = new ThinkFilter();
                double? speed = null;
                await foreach (var line in Lines(response, cancellation))
                {
                    if (line["error"]?.GetValue<string>() is string error)
                        throw new IOException(Sentence(error));
                    if (line["message"]?["content"]?.GetValue<string>() is { Length: > 0 } piece && thinking.Pass(piece) is { Length: > 0 } words)
                        onText(words);
                    if (line["done"]?.GetValue<bool>() == true && line["eval_count"] is not null && line["eval_duration"] is not null)
                    {
                        var count = line["eval_count"]!.GetValue<double>();
                        var nanoseconds = line["eval_duration"]!.GetValue<double>();
                        speed = nanoseconds > 0 ? count / (nanoseconds / 1e9) : null;
                    }
                }
                return speed;
            }
        }

        private async Task<(HttpResponseMessage, HttpRequestMessage)> SendChatAsync(string model, MachineAsk ask, bool withThink,
            CancellationToken cancellation)
        {
            var body = new JsonObject
            {
                ["model"] = model,
                ["stream"] = true,
                ["keep_alive"] = -1,
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["role"] = "system", ["content"] = ask.Instructions },
                    new JsonObject { ["role"] = "user", ["content"] = ask.Question }
                },
                ["options"] = new JsonObject
                {
                    ["num_ctx"] = ask.ContextTokens,
                    ["num_predict"] = ask.MaxTokens,
                    ["temperature"] = Temperature
                }
            };
            if (withThink)
                body["think"] = false;
            var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/chat"))
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
            };
            return (await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation), request);
        }

        private static async IAsyncEnumerable<JsonNode> Lines(HttpResponseMessage response,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (await reader.ReadLineAsync(cancellation) is { } text)
            {
                if (text.Length == 0)
                    continue;
                JsonNode? node;
                try
                {
                    node = JsonNode.Parse(text);
                }
                catch (JsonException)
                {
                    continue;
                }
                if (node is not null)
                    yield return node;
            }
        }

        private static async Task FailIfRefused(HttpResponseMessage response, CancellationToken cancellation)
        {
            if (response.IsSuccessStatusCode)
                return;
            var body = await response.Content.ReadAsStringAsync(cancellation);
            throw new IOException(Sentence(body.Length > 0 ? body : response.ReasonPhrase ?? response.StatusCode.ToString()));
        }

        // Ollama's error as a sentence: its "error" when it is JSON.
        private static string Sentence(string text)
        {
            try
            {
                if (JsonNode.Parse(text)?["error"]?.GetValue<string>() is string error)
                    text = error;
            }
            catch (JsonException)
            {
            }
            text = text.Trim();
            return text.Length == 0 ? Texts.Of("programRefused") : char.ToUpperInvariant(text[0]) + text[1..];
        }

        /// <summary>Leaves out what a model writes between &lt;think&gt; and &lt;/think&gt;, should it think anyway.</summary>
        private sealed class ThinkFilter
        {
            private const string Open = "<think>", Close = "</think>";
            private bool inside;
            private string held = string.Empty;

            public string Pass(string piece)
            {
                var text = held + piece;
                held = string.Empty;
                var kept = new StringBuilder();
                while (text.Length > 0)
                {
                    var mark = inside ? Close : Open;
                    var at = text.IndexOf(mark, StringComparison.Ordinal);
                    if (at >= 0)
                    {
                        if (!inside)
                            kept.Append(text[..at]);
                        text = text[(at + mark.Length)..];
                        inside = !inside;
                        continue;
                    }
                    // A mark may be cut between two pieces: its start waits for the next piece.
                    var cut = PartialEnd(text, mark);
                    if (!inside)
                        kept.Append(text[..^cut]);
                    held = text[^cut..];
                    break;
                }
                return kept.ToString();
            }

            private static int PartialEnd(string text, string mark)
            {
                for (var length = Math.Min(mark.Length - 1, text.Length); length > 0; length--)
                    if (text.EndsWith(mark[..length], StringComparison.Ordinal))
                        return length;
                return 0;
            }
        }
    }

    /// <summary>A Windows job object that ends its processes when it closes - with the service, even one ended by force.</summary>
    internal sealed class JobObject : IDisposable
    {
        private const int ExtendedLimitInformation = 9;
        private const uint KillOnJobClose = 0x2000;
        private readonly IntPtr handle = CreateJobObject(IntPtr.Zero, null);

        public JobObject()
        {
            if (handle == IntPtr.Zero)
                return;
            var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION { LimitFlags = KillOnJobClose } };
            var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
            var pointer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(limits, pointer, false);
                SetInformationJobObject(handle, ExtendedLimitInformation, pointer, (uint)size);
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        public void Add(Process process)
        {
            if (handle != IntPtr.Zero && !AssignProcessToJobObject(handle, process.Handle))
                Log.Write($"The model program was not put in the service's job (error {Marshal.GetLastWin32Error()}).");
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
                CloseHandle(handle);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }
    }
}
