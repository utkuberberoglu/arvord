using ArvordAI.Protocol;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace ArvordAI
{
    /// <summary>
    /// The service's work (the window's, in development): gets the model program and keeps it running, has the model an
    /// administrator chose ready (downloads, loads; unloads when switched off), answers the server's questions piece by
    /// piece, and tells the server and the window what it is doing. Every change of the administrator's comes as a welcome.
    /// Nothing waits on another: the connection, the work and the telling each have their loop.
    /// </summary>
    internal sealed class Agent : IDisposable
    {
        private static readonly TimeSpan TellEvery = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan PieceEvery = TimeSpan.FromMilliseconds(150);
        private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan CrashWindow = TimeSpan.FromMinutes(10);
        private const int MostCrashes = 3;
        private const double ModelNeedsFreeGb = 2;
        private const string ProgramWords = "the model program";
        private static readonly string ProgramName = $"{ProgramWords} (Ollama {OllamaRelease.Version})";

        private readonly HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan };
        private readonly OllamaClient ollama;
        private readonly OllamaRunner runner = new();
        private readonly Action stopService;
        private readonly Lock gate = new();
        private readonly SemaphoreSlim changed = new(0);
        private readonly ConcurrentDictionary<string, CancellationTokenSource> answering = new();
        private AgentState state = new();
        private List<MachineModel> models = [];
        private ServerLink? link;
        private Config? config;
        private CancellationTokenSource? linkStop;
        private CancellationTokenSource? settling;
        private CancellationToken stopping;
        private string? loaded;
        private int contextTokens = 8192;
        private int dirty = 1;

        public Agent(Action stopService)
        {
            this.stopService = stopService;
            ollama = new OllamaClient(http);
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"ArvordAI/{MachineInfo.AppVersion}");
        }

        public async Task RunAsync(CancellationToken stop)
        {
            stopping = stop;
            Log.Prune();
            Log.Write($"Arvord AI {MachineInfo.AppVersion} starts{(Places.Dev ? " (development)" : string.Empty)}.");
            Updater.AfterStart();
            config = Settings.Load();
            Texts.Use(config?.Language); // the company's language as the server last said it, until its welcome
            var key = Settings.Key();
            if (config is null || key is null)
            {
                Set(s => s with { Removed = true });
                StatusFile.Write(state);
                Log.Write("This computer belongs to no server: paste a code in the app's window.");
                await WaitAsync(Timeout.InfiniteTimeSpan, stop);
                return;
            }
            Set(s => s with { Server = config.Server, Removed = false });
            linkStop = CancellationTokenSource.CreateLinkedTokenSource(stop);
            link = new ServerLink(config, key, OnMessage, OnConnection);
            var telling = TellAsync(stop);
            var working = WorkAsync(stop);
            var asking = RequestsAsync(stop);
            var known = await link.RunAsync(OnOpenAsync, linkStop.Token);
            if (!known)
                Removed(Texts.Of("keyUnknown"));
            await Task.WhenAll(working, telling, asking);
        }

        public void Dispose()
        {
            runner.Dispose();
            http.Dispose();
            linkStop?.Dispose();
        }

        // ---- The model program and the model ------------------------------------------------------------------------

        private async Task WorkAsync(CancellationToken stop)
        {
            var crashes = new Queue<DateTime>();
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    if (!OllamaRelease.IsThere)
                    {
                        Log.Write($"Getting {ProgramName}.");
                        Set(s => s with { Problem = null, Pull = new MachinePull(ProgramName, 0, 0) });
                        await OllamaRelease.EnsureAsync(http, (done, total) => Set(s => s with { Pull = new MachinePull(ProgramName, done, total) }), stop);
                        Set(s => s with { Pull = null });
                    }
                    if (!runner.Running)
                    {
                        loaded = null;
                        await runner.StartAsync(ollama, stop);
                        var version = await ollama.VersionAsync(stop);
                        Log.Write($"The model program runs (Ollama {version}).");
                        Set(s => s with { Ollama = version, Ready = null, Problem = null });
                        await RefreshModelsAsync(stop);
                    }

                    var leftDownload = false;
                    using (var settle = CancellationTokenSource.CreateLinkedTokenSource(stop))
                    {
                        settling = settle;
                        try
                        {
                            await SettleAsync(settle.Token);
                        }
                        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
                        {
                            // The administrator changed it meanwhile: settled again below.
                            leftDownload = state.Pull is { } pull && !IsProgram(pull);
                            Set(s => s with { Pull = null });
                        }
                        finally
                        {
                            settling = null;
                        }
                    }
                    if (leftDownload)
                    {
                        // The parts it had downloaded go: Ollama deletes what no model uses when it starts.
                        Log.Write("A download was left for another choice: the model program starts again to clear its parts.");
                        runner.Stop();
                        continue;
                    }

                    await WaitForChangeAsync(CheckEvery, stop);
                    if (!runner.Running && OllamaRelease.IsThere)
                    {
                        var now = DateTime.UtcNow;
                        crashes.Enqueue(now);
                        while (crashes.Count > 0 && now - crashes.Peek() > CrashWindow)
                            crashes.Dequeue();
                        Log.Write($"The model program stopped: {Log.Tail(runner.LogFile, 3)}");
                        Set(s => s with { Ollama = null, Ready = null });
                        if (crashes.Count >= MostCrashes)
                        {
                            Set(s => s with { Problem = Texts.Of("programKeepsStopping", new { tail = Log.Tail(runner.LogFile, 3) }) });
                            await WaitForChangeAsync(CrashWindow, stop);
                            crashes.Clear();
                        }
                    }
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception e)
                {
                    Log.Write($"Work stopped: {e}");
                    Set(s => s with { Pull = null, Problem = Sentence(e) });
                    await WaitForChangeAsync(TimeSpan.FromMinutes(1), stop);
                }
            }
            runner.Stop();
        }

        // The model as the administrator wants it: ready when switched on (downloaded first if needed), unloaded when off.
        private async Task SettleAsync(CancellationToken cancellation)
        {
            var (model, isOn) = Wanted();
            if (!isOn || model is null)
            {
                if (loaded is not null)
                {
                    Log.Write($"Unloading {loaded}.");
                    await ollama.LoadAsync(loaded, keep: false, contextTokens, cancellation);
                    loaded = null;
                }
                Set(s => s with { Ready = null, Problem = null });
                return;
            }
            if (loaded is not null && Same(loaded, model) && state.Ready is not null)
            {
                // Ready as it was: a problem beside it (another model not deleted) has been shown and does not stop the answers.
                if (state.Problem is not null)
                    Set(s => s with { Problem = null });
                if (models.Any(m => !Same(m.Name, model)))
                    await KeepOnlyAsync(model, cancellation); // one not deleted before is tried again
                return;
            }
            if (!models.Any(m => Same(m.Name, model)))
            {
                if (MachineInfo.DiskFreeGb() < ModelNeedsFreeGb)
                    throw new IOException(Texts.Of("diskForModel", new { model, drive = Path.GetPathRoot(Places.Data) }));
                Log.Write($"Downloading {model}.");
                Set(s => s with { Pull = new MachinePull(model, 0, 0), Ready = null, Problem = null });
                await ollama.PullAsync(model, (done, total) => Set(s => s with { Pull = new MachinePull(model, done, total) }), cancellation);
                Set(s => s with { Pull = null });
                await RefreshModelsAsync(cancellation);
                if (link is not null)
                    await link.SendAsync(MachineProtocol.Write(MachineProtocol.Hello, MachineInfo.Hello())); // its disk changed
            }
            if (loaded is not null && !Same(loaded, model))
                await ollama.LoadAsync(loaded, keep: false, contextTokens, cancellation);
            Log.Write($"Loading {model}.");
            Set(s => s with { Ready = null, Problem = null });
            await ollama.LoadAsync(model, keep: true, contextTokens, cancellation);
            loaded = model;
            Set(s => s with { Ready = model, Problem = null });
            Log.Write($"{model} is ready.");
            await KeepOnlyAsync(model, cancellation);
        }

        // The computer keeps only the model in use (user decision 2026-11-07): once it is ready, the others go from its disk.
        // One that is not deleted stays for a later round; the model in use answers all the same.
        private async Task KeepOnlyAsync(string model, CancellationToken cancellation)
        {
            await RefreshModelsAsync(cancellation);
            var deleted = false;
            foreach (var other in models.Where(m => !Same(m.Name, model)).ToList())
            {
                Log.Write($"Deleting {other.Name}: the computer keeps only the model in use.");
                try
                {
                    await ollama.DeleteAsync(other.Name, cancellation);
                    deleted = true;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    Log.Write($"{other.Name} was not deleted; it is tried again later: {e.Message}");
                }
            }
            if (!deleted)
                return;
            await RefreshModelsAsync(cancellation);
            if (link is not null)
                await link.SendAsync(MachineProtocol.Write(MachineProtocol.Hello, MachineInfo.Hello())); // its disk changed
        }

        private async Task RefreshModelsAsync(CancellationToken cancellation)
        {
            models = await ollama.ModelsAsync(cancellation);
            Set(s => s with { Models = models });
        }

        // The window's requests (Requests), to the server in order; the server decides and answers with a welcome or refused.
        private async Task RequestsAsync(CancellationToken stop)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            try
            {
                while (await timer.WaitForNextTickAsync(stop))
                {
                    foreach (var request in Requests.Take())
                    {
                        if (link is not { Connected: true })
                        {
                            Set(s => s with { Notice = Texts.Of("notConnected") });
                            continue;
                        }
                        Log.Write($"The window asks: {request.Action} {request.Model}{(request.IsOn is bool on ? (on ? " on" : " off") : string.Empty)}.");
                        Set(s => s with { Notice = null });
                        await link.SendAsync(MachineProtocol.Write(MachineProtocol.Request, request));
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // stopping
            }
        }

        // ---- The server's messages ------------------------------------------------------------------------------------

        private async Task OnOpenAsync()
        {
            Log.Write($"Connected to {config?.Server}.");
            await link!.SendAsync(MachineProtocol.Write(MachineProtocol.Hello, MachineInfo.Hello()));
            await link.SendAsync(StatusMessage());
        }

        private void OnConnection(bool connected, string? problem)
        {
            if (!connected && problem is not null)
                Log.Write($"Not connected: {problem}");
            Set(s => s with { Connected = connected, LinkProblem = connected ? null : problem });
        }

        private void OnMessage(string type, JsonElement data)
        {
            switch (type)
            {
                case MachineProtocol.Welcome when MachineProtocol.DataOf<MachineWelcome>(data) is { } welcome:
                    KeepLanguage(welcome.Language);
                    var (model, isOn) = Wanted();
                    Set(s => s with { Model = welcome.Model, IsOn = welcome.IsOn, Suggested = welcome.Suggested ?? s.Suggested });
                    if (!Same(model, welcome.Model) || isOn != welcome.IsOn)
                    {
                        Log.Write($"The administrator's choice: {welcome.Model ?? "no model"}, {(welcome.IsOn ? "on" : "off")}.");
                        settling?.Cancel();
                        changed.Release();
                    }
                    Updater.Healthy();
                    _ = Updater.ConsiderAsync(http, config!.Server, welcome.AppSha256, stopping);
                    break;
                case MachineProtocol.Ask when MachineProtocol.DataOf<MachineAsk>(data) is { } ask:
                    _ = Task.Run(() => AnswerAsync(ask));
                    break;
                case MachineProtocol.Cancel when MachineProtocol.DataOf<MachineCancel>(data) is { } cancel:
                    if (answering.TryGetValue(cancel.AskId, out var answer))
                        answer.Cancel();
                    break;
                case MachineProtocol.Remove when MachineProtocol.DataOf<MachineRemove>(data) is { } remove:
                    _ = Task.Run(() => RemoveAsync(remove.Model));
                    break;
                case MachineProtocol.Bye when MachineProtocol.DataOf<MachineBye>(data) is { } bye:
                    Removed(bye.Reason);
                    break;
                case MachineProtocol.Refused when MachineProtocol.DataOf<MachineRefusal>(data) is { } refusal:
                    Log.Write($"The server refused the window's request: {refusal.Problem}");
                    Set(s => s with { Notice = refusal.Problem });
                    break;
            }
        }

        // One answer: the words go to the server in pieces (every PieceEvery), then how it ended.
        private async Task AnswerAsync(MachineAsk ask)
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            answering[ask.AskId] = cancellation;
            var model = state.Ready;
            var buffer = new StringBuilder();
            var finished = false;
            string? problem = null;
            double? speed = null;
            var sendingPieces = Task.Run(async () =>
            {
                while (true)
                {
                    await Task.Delay(PieceEvery);
                    string piece;
                    bool end;
                    lock (buffer)
                    {
                        piece = buffer.ToString();
                        buffer.Clear();
                        end = finished;
                    }
                    if (piece.Length > 0 && link is not null)
                        await link.SendAsync(MachineProtocol.Write(MachineProtocol.Piece, new MachinePiece(ask.AskId, piece)));
                    if (end)
                        return;
                }
            });
            try
            {
                if (model is null || !state.IsOn)
                    throw new IOException(Texts.Of("modelNotReady"));
                contextTokens = ask.ContextTokens;
                speed = await ollama.AnswerAsync(model, ask, words =>
                {
                    lock (buffer)
                        buffer.Append(words);
                }, cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                problem = Texts.Of("stopped");
            }
            catch (Exception e)
            {
                Log.Write($"An answer failed: {e.Message}");
                problem = Sentence(e);
            }
            finally
            {
                lock (buffer)
                    finished = true;
                await sendingPieces;
                answering.TryRemove(ask.AskId, out _);
                if (link is not null)
                    await link.SendAsync(MachineProtocol.Write(MachineProtocol.Done, new MachineDone(ask.AskId, problem, speed)));
            }
        }

        private async Task RemoveAsync(string model)
        {
            try
            {
                var (wanted, _) = Wanted();
                if (Same(model, wanted))
                    return; // still the administrator's choice: the server clears it before it asks
                if (loaded is { } inMemory && Same(model, inMemory))
                {
                    settling?.Cancel();
                    await ollama.LoadAsync(inMemory, keep: false, contextTokens, stopping);
                    loaded = null;
                    Set(s => s with { Ready = null });
                }
                Log.Write($"Deleting {model}.");
                await ollama.DeleteAsync(model, stopping);
                await RefreshModelsAsync(stopping);
                if (link is not null)
                    await link.SendAsync(MachineProtocol.Write(MachineProtocol.Hello, MachineInfo.Hello())); // its disk changed
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Log.Write($"{model} was not deleted: {e.Message}");
                Set(s => s with { Problem = Texts.Of("notDeleted", new { model, problem = Sentence(e) }) });
            }
        }

        // The computer was removed (in Administration → Assistant, or its key no longer works): it forgets its server and stops.
        private void Removed(string reason)
        {
            Log.Write($"Removed from the server: {reason}");
            Settings.Forget();
            Set(s => s with { Removed = true, Connected = false, LinkProblem = reason, Model = null, Ready = null, Pull = null });
            StatusFile.Write(state);
            linkStop?.Cancel();
            runner.Stop();
            stopService();
        }

        // ---- Telling -------------------------------------------------------------------------------------------------

        private async Task TellAsync(CancellationToken stop)
        {
            using var timer = new PeriodicTimer(TellEvery);
            try
            {
                while (await timer.WaitForNextTickAsync(stop))
                {
                    if (Interlocked.Exchange(ref dirty, 0) == 0)
                        continue;
                    StatusFile.Write(state);
                    if (link is not null)
                        await link.SendAsync(StatusMessage());
                }
            }
            catch (OperationCanceledException)
            {
                // stopping
            }
        }

        private byte[] StatusMessage()
        {
            var now = state;
            return MachineProtocol.Write(MachineProtocol.Status, new MachineStatus(now.Ollama, models, now.Ready, now.Pull, now.Problem));
        }

        private void Set(Func<AgentState, AgentState> change)
        {
            lock (gate)
                state = change(state);
            Touch();
        }

        private void Touch() => Interlocked.Exchange(ref dirty, 1);

        private (string? Model, bool IsOn) Wanted()
        {
            lock (gate)
                return (state.Model, state.IsOn);
        }

        // Until the administrator changes something, or at most this long.
        private Task WaitForChangeAsync(TimeSpan most, CancellationToken stop) => changed.WaitAsync(most, stop);

        private static async Task WaitAsync(TimeSpan time, CancellationToken stop)
        {
            try
            {
                await Task.Delay(time, stop);
            }
            catch (OperationCanceledException)
            {
                // stopping
            }
        }

        private static bool Same(string? a, string? b) => ModelNames.Same(a, b);

        /// <summary>Whether a download is the model program's, not a model's - the window tells them apart by it too.</summary>
        public static bool IsProgram(MachinePull pull) => pull.Model.StartsWith(ProgramWords, StringComparison.Ordinal);

        private static string Sentence(Exception e)
        {
            var text = (e is AggregateException { InnerException: { } inner } ? inner : e).Message.Trim();
            return text.Length == 0 ? Texts.Of("somethingWrong") : text;
        }

        // The company's language the server said (its welcome): spoken from now on and kept in config.json, where the window
        // reads it and where this service finds it when it starts again. An older server says none: nothing changes.
        private void KeepLanguage(string? language)
        {
            if (language is null || config is null || !Texts.Use(language) && config.Language == Texts.Language)
                return;
            config = config with { Language = Texts.Language };
            try
            {
                Settings.Save(config);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"The language was not kept: {e.Message}");
            }
        }
    }
}
