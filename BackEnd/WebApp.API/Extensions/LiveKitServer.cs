using App.Application.Features.Meetings;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The media server (LiveKit) this API runs for meetings (user decision 2026-10-15: the official program, a pinned
    /// version - release\download-livekit.ps1). It is started with the API, started again when it stops, stopped with the API -
    /// on Windows even when the API is killed (a job object). Its key is this installation's own: made on the first start
    /// and kept in App_Data (every customer has a different one; nobody types it). It listens for signaling on
    /// Meetings:Port - the browsers reach it through MeetingRelay, on the API's own address - and for media on the RTC
    /// ports. A pass into a meeting is a LiveKit access token: a JWT signed with the key by .NET's own HMAC, no package.
    /// A host's actions (a microphone off, a hand down, someone out) are calls to its room API, on this machine only, with
    /// a pass of the room's administrator that lasts a minute.
    /// </summary>
    public sealed class LiveKitServer(
        IOptions<MeetingOption> options,
        IHostEnvironment environment,
        IServiceScopeFactory scopes,
        MeetingPresence presence,
        ILogger<LiveKitServer> logger) : BackgroundService, IMediaServer
    {
        private const string ApiKey = "bpm";
        // LiveKit's own default; the server refreshes the pass of whoever is connected.
        private static readonly TimeSpan PassLifetime = TimeSpan.FromHours(6);
        private static readonly TimeSpan RestartAfter = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan AdminPassLifetime = TimeSpan.FromMinutes(1);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private static readonly HttpClient Admin = new() { Timeout = TimeSpan.FromSeconds(10) };
        private byte[] key = [];
        private volatile bool running;

        public bool IsRunning => running;

        public string ClientPath => MeetingService.MediaPath;

        /// <summary>The signaling port on this machine (MeetingRelay connects to it).</summary>
        public int Port => options.Value.Port;

        public string PassFor(Guid meetingId, Guid userId, string name)
        {
            var now = DateTimeOffset.UtcNow;
            return Sign(new Dictionary<string, object>
            {
                ["iss"] = ApiKey,
                ["sub"] = userId.ToString(),
                ["name"] = name,
                ["nbf"] = now.AddSeconds(-30).ToUnixTimeSeconds(),
                ["exp"] = now.Add(PassLifetime).ToUnixTimeSeconds(),
                ["video"] = new Dictionary<string, object>
                {
                    ["room"] = meetingId.ToString(),
                    ["roomJoin"] = true,
                    ["canPublish"] = true,
                    ["canSubscribe"] = true,
                    ["canPublishData"] = true,
                    // a raised hand is the person's own attribute (MediaAttributes.Hand)
                    ["canUpdateOwnMetadata"] = true
                }
            });
        }

        public async Task MuteAsync(Guid meetingId, Guid userId)
        {
            var person = await CallAsync(meetingId, "GetParticipant", new Dictionary<string, object>
            {
                ["room"] = meetingId.ToString(),
                ["identity"] = userId.ToString()
            });
            if (person is JsonElement found)
                await MuteMicrophonesAsync(meetingId, found);
        }

        public async Task MuteAllAsync(Guid meetingId, Guid exceptUserId)
        {
            var answer = await CallAsync(meetingId, "ListParticipants", new Dictionary<string, object> { ["room"] = meetingId.ToString() });
            if (answer is not JsonElement list || !list.TryGetProperty("participants", out var people) || people.ValueKind != JsonValueKind.Array)
                return;
            foreach (var person in people.EnumerateArray())
            {
                if (!string.Equals(Text(person, "identity"), exceptUserId.ToString(), StringComparison.OrdinalIgnoreCase))
                    await MuteMicrophonesAsync(meetingId, person);
            }
        }

        // An empty attribute is removed (LiveKit's rule): the hand is down.
        public async Task LowerHandAsync(Guid meetingId, Guid userId) =>
            await CallAsync(meetingId, "UpdateParticipant", new Dictionary<string, object>
            {
                ["room"] = meetingId.ToString(),
                ["identity"] = userId.ToString(),
                ["attributes"] = new Dictionary<string, string> { [MediaAttributes.Hand] = string.Empty }
            });

        public async Task RemoveAsync(Guid meetingId, Guid userId) =>
            await CallAsync(meetingId, "RemoveParticipant", new Dictionary<string, object>
            {
                ["room"] = meetingId.ToString(),
                ["identity"] = userId.ToString()
            });

        // The person's microphones that are on. The answer leaves out values that are the default (an audio track's
        // type, an unknown source); an enum may come as its name or its number.
        private async Task MuteMicrophonesAsync(Guid meetingId, JsonElement person)
        {
            if (!person.TryGetProperty("tracks", out var tracks) || tracks.ValueKind != JsonValueKind.Array)
                return;
            var identity = Text(person, "identity") ?? string.Empty;
            foreach (var track in tracks.EnumerateArray())
            {
                if (!IsMicrophone(track) || (track.TryGetProperty("muted", out var muted) && muted.ValueKind == JsonValueKind.True))
                    continue;
                await CallAsync(meetingId, "MutePublishedTrack", new Dictionary<string, object>
                {
                    ["room"] = meetingId.ToString(),
                    ["identity"] = identity,
                    ["track_sid"] = Text(track, "sid") ?? string.Empty,
                    ["muted"] = true
                });
            }
        }

        private static bool IsMicrophone(JsonElement track)
        {
            if (track.TryGetProperty("source", out var source))
                return source.ValueKind == JsonValueKind.String ? source.GetString() == "MICROPHONE" : source.TryGetInt32(out var number) && number == 2;
            // no source: an audio track (its type left out, or AUDIO) of an unknown source
            return !track.TryGetProperty("type", out var type) || (type.ValueKind == JsonValueKind.String ? type.GetString() == "AUDIO" : type.TryGetInt32(out var kind) && kind == 0);
        }

        private static string? Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        // One call to the room API; its answer (null: none, or it failed - logged; the host's action is then not done).
        private async Task<JsonElement?> CallAsync(Guid meetingId, string method, object body)
        {
            if (!running)
                return null;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{Port}/twirp/livekit.RoomService/{method}")
                {
                    Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AdminPassFor(meetingId));
                using var answer = await Admin.SendAsync(request);
                var text = await answer.Content.ReadAsStringAsync();
                if (!answer.IsSuccessStatusCode)
                {
                    logger.LogWarning("The media server did not do {Method} in meeting {Meeting}: {Status} {Answer}", method, meetingId, (int)answer.StatusCode, text);
                    return null;
                }
                if (text.Length == 0)
                    return null;
                using var json = JsonDocument.Parse(text);
                return json.RootElement.Clone();
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
            {
                logger.LogWarning(error, "The media server could not be asked to do {Method} in meeting {Meeting}.", method, meetingId);
                return null;
            }
        }

        // The room's administrator, for a minute: what the API's own calls go with.
        private string AdminPassFor(Guid meetingId)
        {
            var now = DateTimeOffset.UtcNow;
            return Sign(new Dictionary<string, object>
            {
                ["iss"] = ApiKey,
                ["sub"] = "bpm-api",
                ["nbf"] = now.AddSeconds(-30).ToUnixTimeSeconds(),
                ["exp"] = now.Add(AdminPassLifetime).ToUnixTimeSeconds(),
                ["video"] = new Dictionary<string, object>
                {
                    ["room"] = meetingId.ToString(),
                    ["roomAdmin"] = true
                }
            });
        }

        public MediaPass? Read(string? pass)
        {
            var parts = pass?.Split('.');
            if (parts is not { Length: 3 } || key.Length == 0)
                return null;
            var expected = Encoding.ASCII.GetBytes(Base64Url(HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"))));
            if (!CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(parts[2])))
                return null;
            try
            {
                using var json = JsonDocument.Parse(FromBase64Url(parts[1]));
                var claims = json.RootElement;
                if (DateTimeOffset.FromUnixTimeSeconds(claims.GetProperty("exp").GetInt64()) < DateTimeOffset.UtcNow)
                    return null;
                return Guid.TryParse(claims.GetProperty("sub").GetString(), out var userId)
                    && Guid.TryParse(claims.GetProperty("video").GetProperty("room").GetString(), out var meetingId)
                    ? new MediaPass(meetingId, userId)
                    : null;
            }
            catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                return null; // not one of ours
            }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var settings = options.Value;
            if (!settings.Run)
            {
                logger.LogInformation("Meetings are off on this server (Meetings:Run).");
                return;
            }
            var program = Find(settings.ServerPath);
            if (program is null)
            {
                logger.LogWarning("Meetings are off: the media server is not at {Path}. Run release\\download-livekit.ps1.", settings.ServerPath);
                return;
            }
            var data = Path.Combine(environment.ContentRootPath, "App_Data");
            Directory.CreateDirectory(data);
            var secret = SecretIn(data);
            key = Encoding.UTF8.GetBytes(secret);
            var config = Path.Combine(data, "livekit.yaml");
            await File.WriteAllTextAsync(config, ConfigOf(settings, secret), stoppingToken);
            StopLeftovers(program);

            while (!stoppingToken.IsCancellationRequested)
            {
                // A new media server: nobody is in any meeting.
                presence.Forget();
                await ResetAsync();
                using var process = Start(program, config);
                if (process is not null)
                {
                    running = true;
                    try
                    {
                        await process.WaitForExitAsync(stoppingToken);
                        logger.LogWarning("The media server stopped (exit code {Code}); it starts again in {Wait}.", process.ExitCode, RestartAfter);
                    }
                    catch (OperationCanceledException)
                    {
                        Stop(process);
                    }
                    finally
                    {
                        running = false;
                    }
                }
                try
                {
                    await Task.Delay(RestartAfter, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        // The program: from the content root, else next to the API's own files (a published API).
        private string? Find(string path)
        {
            foreach (var root in new[] { environment.ContentRootPath, AppContext.BaseDirectory })
            {
                var full = Path.GetFullPath(Path.Combine(root, path));
                if (File.Exists(full))
                    return full;
            }
            return null;
        }

        // The installation's own secret, made once (64 hex characters: no quoting in the configuration).
        private static string SecretIn(string folder)
        {
            var file = Path.Combine(folder, "meetings.key");
            if (File.Exists(file) && File.ReadAllText(file).Trim() is { Length: 64 } kept)
                return kept;
            var made = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            File.WriteAllText(file, made);
            return made;
        }

        private string ConfigOf(MeetingOption settings, string secret)
        {
            var config = new StringBuilder();
            config.AppendLine($"port: {settings.Port}");
            config.AppendLine("rtc:");
            config.AppendLine($"  tcp_port: {settings.RtcTcpPort}");
            config.AppendLine($"  port_range_start: {settings.RtcPortStart}");
            config.AppendLine($"  port_range_end: {settings.RtcPortEnd}");
            config.AppendLine("  use_external_ip: false");
            if (!string.IsNullOrWhiteSpace(settings.NodeIp))
                config.AppendLine($"  node_ip: {settings.NodeIp.Trim()}");
            // The TURN relay, when the customer turned it on (MeetingOption: a domain and a port).
            var tls = settings.TurnTlsPort > 0 && !string.IsNullOrWhiteSpace(settings.TurnCertFile) && !string.IsNullOrWhiteSpace(settings.TurnKeyFile);
            if (!string.IsNullOrWhiteSpace(settings.TurnDomain) && (settings.TurnUdpPort > 0 || tls))
            {
                config.AppendLine("turn:");
                config.AppendLine("  enabled: true");
                config.AppendLine($"  domain: {settings.TurnDomain.Trim()}");
                if (settings.TurnUdpPort > 0)
                    config.AppendLine($"  udp_port: {settings.TurnUdpPort}");
                if (tls)
                {
                    config.AppendLine($"  tls_port: {settings.TurnTlsPort}");
                    config.AppendLine($"  cert_file: {Quoted(settings.TurnCertFile!)}");
                    config.AppendLine($"  key_file: {Quoted(settings.TurnKeyFile!)}");
                }
            }
            config.AppendLine("keys:");
            config.AppendLine($"  {ApiKey}: {secret}");
            config.AppendLine("room:");
            config.AppendLine("  empty_timeout: 300");
            config.AppendLine("  departure_timeout: 20");
            config.AppendLine("logging:");
            config.AppendLine("  level: info");
            return config.ToString();
        }

        // A path in the YAML file: from the content root when relative, quoted (Windows paths have backslashes and colons).
        private string Quoted(string path) =>
            "'" + Path.GetFullPath(Path.Combine(environment.ContentRootPath, path)).Replace("'", "''") + "'";

        private Process? Start(string program, string config)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo(program, $"--config \"{config}\"")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        WorkingDirectory = Path.GetDirectoryName(program)!
                    }
                };
                process.OutputDataReceived += (_, line) => Log(line.Data);
                process.ErrorDataReceived += (_, line) => Log(line.Data);
                process.Start();
                ChildProcesses.EndWithThisProcess(process);
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                logger.LogInformation("Media server (LiveKit) started: signaling on port {Port}, media on {Tcp}/tcp and {From}-{To}/udp.",
                    options.Value.Port, options.Value.RtcTcpPort, options.Value.RtcPortStart, options.Value.RtcPortEnd);
                return process;
            }
            catch (Exception error)
            {
                logger.LogError(error, "The media server could not be started: {Program}", program);
                return null;
            }
        }

        private void Log(string? line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return;
            if (line.Contains("ERROR", StringComparison.Ordinal))
                logger.LogWarning("LiveKit: {Line}", line);
            else
                logger.LogDebug("LiveKit: {Line}", line);
        }

        private void Stop(Process process)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                logger.LogDebug(error, "The media server had already stopped.");
            }
        }

        // A media server this API left running before (it was killed where no job object held it): it holds the ports.
        private void StopLeftovers(string program)
        {
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(program)))
            {
                try
                {
                    if (string.Equals(process.MainModule?.FileName, program, StringComparison.OrdinalIgnoreCase))
                    {
                        process.Kill(entireProcessTree: true);
                        logger.LogInformation("A media server left running before was stopped (process {Id}).", process.Id);
                    }
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // another user's process, or gone meanwhile
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        private async Task ResetAsync()
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IMeetingService>().ResetAsync();
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Who was in a meeting could not be closed; it is closed when they leave.");
            }
        }

        private string Sign(object claims)
        {
            var header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }, Json));
            var body = Base64Url(JsonSerializer.SerializeToUtf8Bytes(claims, Json));
            var signature = Base64Url(HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{header}.{body}")));
            return $"{header}.{body}.{signature}";
        }

        private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] FromBase64Url(string text)
        {
            var padded = text.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '='));
        }
    }

    /// <summary>
    /// Child processes that end with this one. On Windows they go into a job object that is closed - and they are killed -
    /// when this process's handle to it closes: when the API stops, also when it is killed. Elsewhere nothing is done here
    /// (the API stops them when it stops).
    /// </summary>
    internal static class ChildProcesses
    {
        private const int ExtendedLimitInformation = 9;
        private const uint KillOnJobClose = 0x2000;
        private static readonly Lazy<IntPtr> Job = new(CreateJob);

        public static void EndWithThisProcess(Process child)
        {
            if (OperatingSystem.IsWindows() && Job.Value != IntPtr.Zero)
                AssignProcessToJobObject(Job.Value, child.Handle);
        }

        private static IntPtr CreateJob()
        {
            if (!OperatingSystem.IsWindows())
                return IntPtr.Zero;
            var job = CreateJobObject(IntPtr.Zero, null);
            var limits = new JobObjectExtendedLimitInformation
            {
                BasicLimitInformation = new JobObjectBasicLimitInformation { LimitFlags = KillOnJobClose }
            };
            var length = Marshal.SizeOf<JobObjectExtendedLimitInformation>();
            var pointer = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(limits, pointer, false);
                return SetInformationJobObject(job, ExtendedLimitInformation, pointer, (uint)length) ? job : IntPtr.Zero;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [StructLayout(LayoutKind.Sequential)]
        private struct JobObjectBasicLimitInformation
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
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JobObjectExtendedLimitInformation
        {
            public JobObjectBasicLimitInformation BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }
    }
}
