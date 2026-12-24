using App.Application.Contracts.Persistence;
using App.Application.Features.Assistant;
using App.Application.Features.Auth;
using App.Domain.Entities;
using App.Domain.Options;
using ArvordAI.Protocol;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The assistant's computers, connected (user decision 2026-11-07): each runs the Arvord AI app (AssistantPC/) with
    /// Ollama and opens one WebSocket out to this server with its key (MachineProtocol). Here, in this server's memory: who is
    /// connected, what each told it is (its memory, graphics cards, models, a download), when one went, how fast it last
    /// answered. It is the assistant's model (IAssistantModel): a question goes to a connected computer that is switched on
    /// with its chosen model ready, and the answer comes back piece by piece. An administrator's change (AssistantMachineService)
    /// is told to the computer at once; a change of a computer is told to the administrators' page, gathered once a second.
    /// </summary>
    public sealed class AssistantLink : IAssistantModel, IAssistantLink, IDisposable
    {
        private const int QueueLength = 64;
        private static readonly TimeSpan TellEvery = TimeSpan.FromSeconds(1);
        private readonly ConcurrentDictionary<Guid, Connection> connections = new();
        private readonly ConcurrentDictionary<Guid, DateTime> lastSeen = new();
        private readonly ConcurrentDictionary<Guid, (double TokensPerSecond, DateTime At)> speeds = new();
        private readonly ConcurrentDictionary<string, PendingAnswer> answers = new();
        private readonly IServiceScopeFactory scopes;
        private readonly IOptions<AssistantOption> options;
        private readonly ILogger<AssistantLink> logger;
        private readonly string? appFile;
        private readonly Timer tellTimer;
        private readonly Lock appHashLock = new();
        private (DateTime WrittenAt, string Sha256)? appHash;
        private int changed;

        public AssistantLink(IServiceScopeFactory scopes, IOptions<AssistantOption> options, IConfiguration configuration,
            IWebHostEnvironment environment, ILogger<AssistantLink> logger)
        {
            this.scopes = scopes;
            this.options = options;
            this.logger = logger;
            appFile = FrontendExtensions.RootOf(configuration, environment) is string root
                ? Path.Combine(root, MachineProtocol.AppPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar))
                : null;
            tellTimer = new Timer(_ => _ = TellAsync(), null, TellEvery, TellEvery);
        }

        public string? AppUrl => appFile is not null && File.Exists(appFile) ? MachineProtocol.AppPath : null;

        // ---- IAssistantModel ------------------------------------------------------------------------------------------

        public async Task<string?> WriteAsync(string instructions, string question, Action<string> onText, CancellationToken cancellation)
        {
            var computer = connections.Values.Where(c => c.IsReady).OrderBy(c => c.Since).FirstOrDefault();
            if (computer is null)
                return null;
            var (text, _, problem) = await AskAsync(computer, instructions, question, options.Value.MaxAnswerTokens, onText, cancellation);
            if (problem is not null)
                logger.LogWarning("The assistant's computer {Machine} did not answer: {Problem}", computer.MachineId, problem);
            return problem is null ? text : null;
        }

        // ---- IAssistantLink -------------------------------------------------------------------------------------------

        public MachineLive StateOf(Guid machineId)
        {
            if (!connections.TryGetValue(machineId, out var c))
                return MachineLive.Away(lastSeen.TryGetValue(machineId, out var seen) ? seen : null);
            var hello = c.Hello;
            var status = c.Status;
            var speed = speeds.TryGetValue(machineId, out var s) ? s : ((double, DateTime)?)null;
            return new MachineLive(true, null, hello?.App, status?.Ollama, hello?.MemoryGb,
                (hello?.Gpus ?? []).Select(g => new LiveGpu(g.Name, g.MemoryGb)).ToList(),
                hello?.DiskFreeGb, (status?.Models ?? []).Select(m => new LiveModel(m.Name, m.SizeGb)).ToList(),
                status?.Ready, status?.Pull is { } pull ? new LivePull(pull.Model, pull.Completed, pull.Total) : null,
                speed?.Item1, speed?.Item2, status?.Problem);
        }

        public Task ChangedAsync(Guid machineId)
        {
            if (!connections.TryGetValue(machineId, out var connection))
                return Task.CompletedTask; // it reads its row when it connects
            using var scope = scopes.CreateScope();
            var machine = scope.ServiceProvider.GetRequiredService<IGenericRepository<AssistantMachine>>()
                .Where(m => m.Id == machineId).FirstOrDefault();
            if (machine is not null)
            {
                connection.Settle(machine.Ison, machine.Model);
                connection.Send(MachineProtocol.Write(MachineProtocol.Welcome, WelcomeOf(connection)));
                Note();
            }
            return Task.CompletedTask;
        }

        public void RemoveModel(Guid machineId, string model)
        {
            if (connections.TryGetValue(machineId, out var connection))
                connection.Send(MachineProtocol.Write(MachineProtocol.Remove, new MachineRemove(model)));
        }

        public void Forget(Guid machineId)
        {
            lastSeen.TryRemove(machineId, out _);
            speeds.TryRemove(machineId, out _);
            if (connections.TryGetValue(machineId, out var connection))
                connection.SendLast(MachineProtocol.Write(MachineProtocol.Bye, new MachineBye(App.Application.Texts.Text.Of("api.computerRemoved"))));
        }

        public async Task<(double? TokensPerSecond, string? Problem)> TestAsync(Guid machineId, CancellationToken cancellation)
        {
            if (!connections.TryGetValue(machineId, out var connection) || !connection.IsReady)
                return (null, App.Application.Texts.Text.Of("api.computerNotReady"));
            var (_, speed, problem) = await AskAsync(connection, "You are being tested. Answer in one short sentence.",
                "Say hello and tell what you are.", 60, _ => { }, cancellation);
            return problem is null ? (speed, null) : (null, problem);
        }

        // ---- One computer's connection --------------------------------------------------------------------------------

        /// <summary>Holds the computer's connection until it closes; a newer connection of the same computer takes its place.</summary>
        public async Task RunAsync(WebSocket socket, AssistantMachine machine, CancellationToken aborted)
        {
            var connection = new Connection(machine.Id, socket);
            connection.Settle(machine.Ison, machine.Model);
            if (connections.TryGetValue(machine.Id, out var older))
                older.Close();
            connections[machine.Id] = connection;
            lastSeen.TryRemove(machine.Id, out _);
            Note();
            try
            {
                connection.Send(MachineProtocol.Write(MachineProtocol.Welcome, WelcomeOf(connection)));
                var sending = connection.SendAsync(aborted);
                await ReceiveAsync(connection, aborted);
                connection.Complete();
                await sending;
            }
            catch (Exception e) when (e is WebSocketException or OperationCanceledException or ChannelClosedException)
            {
                // the computer went away (asleep, off, its network): it connects again
            }
            finally
            {
                if (connections.TryRemove(new KeyValuePair<Guid, Connection>(machine.Id, connection)))
                    lastSeen[machine.Id] = DateTime.UtcNow;
                foreach (var (_, answer) in answers.Where(a => a.Value.Connection == connection))
                    answer.End(App.Application.Texts.Text.Of("api.computerWentAway"), null);
                Note();
            }
        }

        private async Task ReceiveAsync(Connection connection, CancellationToken aborted)
        {
            var buffer = new byte[16 * 1024];
            using var message = new MemoryStream();
            while (connection.Socket.State == WebSocketState.Open)
            {
                var result = await connection.Socket.ReceiveAsync(buffer, aborted);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await connection.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    return;
                }
                message.Write(buffer, 0, result.Count);
                if (message.Length > MachineProtocol.MaxMessageBytes)
                {
                    await connection.Socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, null, CancellationToken.None);
                    return;
                }
                if (!result.EndOfMessage)
                    continue;
                if (result.MessageType == WebSocketMessageType.Text)
                    Take(connection, message.ToArray());
                message.SetLength(0);
            }
        }

        // One message of the computer.
        private void Take(Connection connection, byte[] bytes)
        {
            if (MachineProtocol.Read(bytes) is not { } read)
                return;
            switch (read.Type)
            {
                case MachineProtocol.Hello when MachineProtocol.DataOf<MachineHello>(read.Data) is { } hello:
                    connection.Hello = hello;
                    connection.Send(MachineProtocol.Write(MachineProtocol.Welcome, WelcomeOf(connection))); // what fits it, now known
                    Note();
                    break;
                case MachineProtocol.Request when MachineProtocol.DataOf<MachineRequest>(read.Data) is { } request:
                    _ = RequestAsync(connection, request);
                    break;
                case MachineProtocol.Status when MachineProtocol.DataOf<MachineStatus>(read.Data) is { } status:
                    connection.Status = status;
                    Note();
                    break;
                case MachineProtocol.Piece when MachineProtocol.DataOf<MachinePiece>(read.Data) is { } piece:
                    if (answers.TryGetValue(piece.AskId, out var growing) && growing.Connection == connection)
                        growing.Add(piece.Text);
                    break;
                case MachineProtocol.Done when MachineProtocol.DataOf<MachineDone>(read.Data) is { } done:
                    if (done.TokensPerSecond is double speed && speed > 0)
                    {
                        speeds[connection.MachineId] = (Math.Round(speed, 1), DateTime.UtcNow);
                        Note();
                    }
                    if (answers.TryGetValue(done.AskId, out var ended) && ended.Connection == connection)
                        ended.End(done.Problem, done.TokensPerSecond);
                    break;
            }
        }

        // A question to one computer: its answer (the text, how fast, or the problem). The text so far goes to onText.
        private async Task<(string? Text, double? Speed, string? Problem)> AskAsync(Connection connection, string instructions,
            string question, int maxTokens, Action<string> onText, CancellationToken cancellation)
        {
            var askId = Guid.NewGuid().ToString("N");
            var answer = new PendingAnswer(connection, onText);
            answers[askId] = answer;
            try
            {
                connection.Send(MachineProtocol.Write(MachineProtocol.Ask,
                    new MachineAsk(askId, instructions, question, maxTokens, options.Value.ContextTokens)));
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                limit.CancelAfter(TimeSpan.FromSeconds(Math.Max(10, options.Value.TimeoutSeconds)));
                using (limit.Token.Register(() => answer.End(App.Application.Texts.Text.Of("api.tookTooLong"), null)))
                {
                    var result = await answer.Task;
                    if (limit.IsCancellationRequested)
                        connection.Send(MachineProtocol.Write(MachineProtocol.Cancel, new MachineCancel(askId)));
                    return result;
                }
            }
            finally
            {
                answers.TryRemove(askId, out _);
            }
        }

        // What the computer is to do (its row's choices), the app the server gives, and the suggested models with whether each
        // fits the memory it told (unknown before its hello: then all are offered).
        private MachineWelcome WelcomeOf(Connection connection)
        {
            var hello = connection.Hello;
            var graphics = (hello?.Gpus ?? []).Select(g => g.MemoryGb ?? 0).DefaultIfEmpty(0).Max();
            return new MachineWelcome(connection.Model, connection.IsOn, AppSha256(), AssistantMachineRules.Suggested
                .Select(s => new MachineSuggestion(s.Name, s.SizeGb, s.MemoryGb, s.Note, AssistantMachineRules.Fits(s.MemoryGb, hello?.MemoryGb, graphics)))
                .ToList(), App.Application.Texts.Text.Language);
        }

        // A request from the computer's window (its administrator, Windows asked): done as the page does it, through the same
        // service and rules - its welcome follows from there; a refusal goes back in words.
        private async Task RequestAsync(Connection connection, MachineRequest request)
        {
            string? problem;
            try
            {
                using var scope = scopes.CreateScope();
                var machines = scope.ServiceProvider.GetRequiredService<IAssistantMachineService>();
                var result = request.Action switch
                {
                    MachineActions.Choose => await machines.ChooseModelAsync(connection.MachineId, request.Model),
                    MachineActions.Remove => await machines.RemoveModelAsync(connection.MachineId, request.Model),
                    MachineActions.Switch when request.IsOn is bool on => await machines.SwitchAsync(connection.MachineId, on),
                    _ => null
                };
                problem = result is null ? App.Application.Texts.Text.Of("api.unknownRequest")
                    : result.IsFail ? string.Join(" ", result.ErrorMessage) : null;
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "A request of the assistant's computer {Machine} failed", connection.MachineId);
                problem = App.Application.Texts.Text.Of("api.serverCouldNot");
            }
            if (problem is not null)
                connection.Send(MachineProtocol.Write(MachineProtocol.Refused, new MachineRefusal(problem)));
        }

        // The app's file the server gives, by its hash: read again only when the file changed.
        private string? AppSha256()
        {
            if (appFile is null || !File.Exists(appFile))
                return null;
            var writtenAt = File.GetLastWriteTimeUtc(appFile);
            lock (appHashLock)
            {
                if (appHash is { } known && known.WrittenAt == writtenAt)
                    return known.Sha256;
                try
                {
                    using var file = File.OpenRead(appFile);
                    var sha = Convert.ToHexStringLower(SHA256.HashData(file));
                    appHash = (writtenAt, sha);
                    return sha;
                }
                catch (IOException)
                {
                    return null; // being replaced: the next welcome has it
                }
            }
        }

        // ---- The administrators' page ---------------------------------------------------------------------------------

        private void Note() => Interlocked.Exchange(ref changed, 1);

        private async Task TellAsync()
        {
            if (Interlocked.Exchange(ref changed, 0) == 0)
                return;
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IAssistantMachineService>().TellAdministratorsAsync();
            }
            catch (Exception problem)
            {
                logger.LogWarning(problem, "The administrators were not told of the assistant's computers; they are with the next change.");
            }
        }

        public void Dispose() => tellTimer.Dispose();

        /// <summary>A computer's open connection: its send queue and what it told.</summary>
        private sealed class Connection(Guid machineId, WebSocket socket)
        {
            private readonly Channel<byte[]> queue = System.Threading.Channels.Channel.CreateBounded<byte[]>(
                new BoundedChannelOptions(QueueLength) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
            private volatile bool isOn;
            private volatile string? model;

            public Guid MachineId { get; } = machineId;
            public WebSocket Socket { get; } = socket;
            public DateTime Since { get; } = DateTime.UtcNow;
            public MachineHello? Hello { get; set; }
            public MachineStatus? Status { get; set; }

            /// <summary>What its row says: switched on, the chosen model.</summary>
            public bool IsOn => isOn;
            public string? Model => model;

            /// <summary>Switched on, with its chosen model loaded: it may answer.</summary>
            public bool IsReady => isOn && AssistantMachineRules.SameModel(Status?.Ready, model) && Status?.Problem is null;

            /// <summary>What its row says now.</summary>
            public void Settle(bool on, string? chosen)
            {
                isOn = on;
                model = chosen;
            }

            public void Send(byte[] message)
            {
                if (queue.Writer.TryWrite(message))
                    return;
                Close(); // it cannot keep up: it connects again
            }

            /// <summary>The last message: sent, then the connection closes.</summary>
            public void SendLast(byte[] message)
            {
                queue.Writer.TryWrite(message);
                queue.Writer.TryComplete();
            }

            public void Complete() => queue.Writer.TryComplete();

            public void Close()
            {
                queue.Writer.TryComplete();
                Socket.Abort();
            }

            public async Task SendAsync(CancellationToken aborted)
            {
                await foreach (var message in queue.Reader.ReadAllAsync(aborted))
                    await Socket.SendAsync(message, WebSocketMessageType.Text, true, aborted);
                if (Socket.State == WebSocketState.Open)
                    await Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            }
        }

        /// <summary>An answer on its way: the text so far, and how it ended.</summary>
        private sealed class PendingAnswer(Connection connection, Action<string> onText)
        {
            private readonly StringBuilder text = new();
            private readonly TaskCompletionSource<(string? Text, double? Speed, string? Problem)> ended =
                new(TaskCreationOptions.RunContinuationsAsynchronously);

            public Connection Connection { get; } = connection;
            public Task<(string? Text, double? Speed, string? Problem)> Task => ended.Task;

            public void Add(string piece)
            {
                if (piece.Length == 0 || ended.Task.IsCompleted)
                    return;
                text.Append(piece);
                onText(text.ToString());
            }

            public void End(string? problem, double? speed) =>
                ended.TrySetResult(problem is null ? (text.ToString().Trim(), speed, null) : (null, null, problem));
        }
    }

    /// <summary>
    /// The pairing code (IAssistantCodes): the new computer's Id sealed with ASP.NET Core Data Protection (the server's own
    /// keys, like the sign-in's links), good for Assistant:PairingMinutes; written in the protocol's form with the server's
    /// address in front, so the app knows where to go.
    /// </summary>
    public sealed class AssistantCodes(IDataProtectionProvider protection) : IAssistantCodes
    {
        private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("BPM.Assistant.Pairing").ToTimeLimitedDataProtector();

        public string CodeOf(string address, Guid machineId, TimeSpan life) =>
            MachineProtocol.CodeOf(address, protector.Protect(machineId.ToString("N"), life));

        public Guid? MachineOf(string? sealedPart)
        {
            // The app sends the sealed part; the whole line is taken too.
            var part = MachineProtocol.ReadCode(sealedPart) is { } code ? code.Sealed : sealedPart?.Trim();
            if (string.IsNullOrEmpty(part))
                return null;
            try
            {
                return Guid.TryParseExact(protector.Unprotect(part), "N", out var id) ? id : null;
            }
            catch (CryptographicException)
            {
                return null; // not ours, changed or expired
            }
        }
    }

    public static class AssistantLinkEndpoints
    {
        /// <summary>
        /// The computer's endpoints (MachineProtocol): its WebSocket (after MapRealtime, which turns WebSockets on), its
        /// pairing and its leaving. They are the computer's own - its key, not a person's sign-in - and outside Swagger.
        /// </summary>
        public static WebApplication MapAssistantLink(this WebApplication app)
        {
            app.Map(MachineProtocol.SocketPath, async (HttpContext context, AssistantLink link, IAssistantMachineService machines) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
                if (MachineProtocol.ReadAuthorization(context.Request.Headers.Authorization) is not { } who
                    || machines.Verify(who.MachineId, who.Key) is not { } machine)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                await link.RunAsync(socket, machine, context.RequestAborted);
            }).ExcludeFromDescription().AllowAnonymous();

            app.MapPost(MachineProtocol.PairPath, async (HttpContext context, MachinePairRequest request, IAssistantMachineService machines,
                ISignInThrottle throttle) =>
            {
                if (!throttle.TryTake(context.Connection.RemoteIpAddress?.ToString(), "assistant.pair"))
                    return Results.Json(new MachineRefusal(App.Application.Texts.Text.Of("api.tooManyTries")), MachineProtocol.Json,
                        statusCode: StatusCodes.Status429TooManyRequests);
                var (pairing, problem) = await machines.PairAsync(request.Code, request.Name);
                return pairing is null
                    ? Results.Json(new MachineRefusal(problem ?? App.Application.Texts.Text.Of("api.codeRefused")), MachineProtocol.Json, statusCode: StatusCodes.Status400BadRequest)
                    : Results.Json(new MachinePairAnswer(pairing.MachineId, pairing.Key, App.Application.Texts.Text.Language), MachineProtocol.Json);
            }).ExcludeFromDescription().AllowAnonymous().WithMetadata(new RequestSizeLimitAttribute(SignIn.OpenRequestBytes));

            app.MapPost(MachineProtocol.LeavePath, async (HttpContext context, IAssistantMachineService machines) =>
                MachineProtocol.ReadAuthorization(context.Request.Headers.Authorization) is { } who && await machines.LeaveAsync(who.MachineId, who.Key)
                    ? Results.NoContent()
                    : Results.Unauthorized()).ExcludeFromDescription().AllowAnonymous().WithMetadata(new RequestSizeLimitAttribute(SignIn.OpenRequestBytes));
            return app;
        }
    }
}
