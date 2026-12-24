using App.Application.Features.Meetings;
using System.Net.WebSockets;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The browsers' way to the media server's signaling (user decision 2026-10-15: the API runs it): on the API's own
    /// address and certificate, so nothing else needs one or is exposed - the media itself goes straight to the media
    /// ports, encrypted by WebRTC. A pass (access_token) is checked first and the meeting asked whether its person may go
    /// in (IMeetingService.RefusalAsync); then the connection is relayed both ways, or the client's validation call
    /// answered by the media server. Who is in a meeting is known from these connections (MeetingPresence).
    /// </summary>
    public static class MeetingRelay
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

        public static WebApplication MapMeetings(this WebApplication app)
        {
            app.Map(MeetingService.MediaPath + "/{**rest}", async (HttpContext context, string? rest, IMediaServer media, LiveKitServer server,
                MeetingPresence presence, IServiceScopeFactory scopes) =>
            {
                var path = rest ?? string.Empty;
                // Only the client's own calls (rtc, rtc/validate, ...): the media server's admin API stays unreachable. Looked at as
                // the media server would be asked, dot segments followed ("rtc/../twirp" is not one of them).
                if (!Uri.TryCreate("http://localhost/" + path, UriKind.Absolute, out var asked)
                    || !asked.AbsolutePath.StartsWith("/rtc", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                var token = PassOf(context.Request);
                if (media.Read(token) is not MediaPass pass)
                {
                    await RefuseAsync(context, StatusCodes.Status401Unauthorized, App.Application.Texts.Text.Of("api.meetingLinkExpired"));
                    return;
                }
                string? refusal;
                using (var scope = scopes.CreateScope())
                    refusal = await scope.ServiceProvider.GetRequiredService<IMeetingService>().RefusalAsync(pass);
                if (refusal is not null)
                {
                    await RefuseAsync(context, StatusCodes.Status403Forbidden, refusal);
                    return;
                }
                // The media server reads the pass from the address (the relay sends it no headers of the caller's).
                var query = context.Request.Query.ContainsKey("access_token")
                    ? context.Request.QueryString
                    : context.Request.QueryString.Add("access_token", token);
                var target = $"127.0.0.1:{server.Port}/{path}{query}";
                if (context.WebSockets.IsWebSocketRequest)
                    await RelayAsync(context, new Uri("ws://" + target), pass, presence);
                else
                    await ForwardAsync(context, new Uri("http://" + target));
            }).ExcludeFromDescription().AllowAnonymous(); // its own pass (the LiveKit token), not a sign-in
            return app;
        }

        // The pass: in the address (the browser's LiveKit client), or as a Bearer header (the phone apps' LiveKit client).
        private static string PassOf(HttpRequest request)
        {
            var token = request.Query["access_token"].ToString();
            var header = request.Headers.Authorization.ToString();
            return token.Length == 0 && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header["Bearer ".Length..].Trim() : token;
        }

        private static async Task RefuseAsync(HttpContext context, int status, string why)
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync(why);
        }

        private static async Task RelayAsync(HttpContext context, Uri target, MediaPass pass, MeetingPresence presence)
        {
            using var upstream = new ClientWebSocket();
            foreach (var protocol in context.WebSockets.WebSocketRequestedProtocols)
                upstream.Options.AddSubProtocol(protocol);
            try
            {
                await upstream.ConnectAsync(target, context.RequestAborted);
            }
            catch (Exception error) when (error is WebSocketException or HttpRequestException or OperationCanceledException)
            {
                context.Response.StatusCode = StatusCodes.Status502BadGateway;
                return;
            }
            using var browser = await context.WebSockets.AcceptWebSocketAsync(upstream.SubProtocol);
            presence.In(pass);
            using var done = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            try
            {
                var toServer = PumpAsync(browser, upstream, done.Token);
                var toBrowser = PumpAsync(upstream, browser, done.Token);
                await Task.WhenAny(toServer, toBrowser);
                done.Cancel();
                await Task.WhenAll(Quietly(toServer), Quietly(toBrowser));
            }
            finally
            {
                presence.Out(pass);
            }
        }

        // One direction until it closes; the close goes on to the other side.
        private static async Task PumpAsync(WebSocket from, WebSocket to, CancellationToken token)
        {
            var buffer = new byte[16 * 1024];
            while (!token.IsCancellationRequested)
            {
                var received = await from.ReceiveAsync(buffer, token);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    if (to.State is WebSocketState.Open or WebSocketState.CloseReceived)
                        await to.CloseOutputAsync(from.CloseStatus ?? WebSocketCloseStatus.NormalClosure, from.CloseStatusDescription, CancellationToken.None);
                    return;
                }
                await to.SendAsync(buffer.AsMemory(0, received.Count), received.MessageType, received.EndOfMessage, token);
            }
        }

        private static async Task Quietly(Task pump)
        {
            try
            {
                await pump;
            }
            catch (Exception error) when (error is WebSocketException or OperationCanceledException or ObjectDisposedException)
            {
                // one side went away: the other is closed with it
            }
        }

        // The client's HTTP calls (its validation, when its connection failed): the media server's answer as it is.
        private static async Task ForwardAsync(HttpContext context, Uri target)
        {
            try
            {
                using var answer = await Http.GetAsync(target, context.RequestAborted);
                context.Response.StatusCode = (int)answer.StatusCode;
                if (answer.Content.Headers.ContentType is { } type)
                    context.Response.ContentType = type.ToString();
                await answer.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
            {
                context.Response.StatusCode = StatusCodes.Status502BadGateway;
            }
        }
    }

    /// <summary>
    /// Who is in which meeting, from their open media connections (MeetingRelay): the first one opening is "came in", the
    /// last one closing - and staying closed for a few seconds, as a browser reconnects on a network change - is "went".
    /// Both are written by the meeting's service in a scope of their own.
    /// </summary>
    public sealed class MeetingPresence(IServiceScopeFactory scopes, ILogger<MeetingPresence> logger)
    {
        private static readonly TimeSpan LeaveAfter = TimeSpan.FromSeconds(10);
        private readonly Dictionary<MediaPass, State> open = new();
        private readonly object gate = new();

        private sealed class State
        {
            public int Connections;
            public CancellationTokenSource? Leaving;
        }

        public void In(MediaPass pass)
        {
            bool came;
            lock (gate)
            {
                came = !open.TryGetValue(pass, out var state);
                if (state is null)
                    open[pass] = state = new State();
                state.Connections++;
                state.Leaving?.Cancel();
                state.Leaving = null;
            }
            if (came)
                _ = RecordAsync(service => service.JoinedAsync(pass));
        }

        public void Out(MediaPass pass)
        {
            CancellationTokenSource leaving;
            lock (gate)
            {
                if (!open.TryGetValue(pass, out var state) || --state.Connections > 0)
                    return;
                leaving = state.Leaving = new CancellationTokenSource();
            }
            _ = LeaveLaterAsync(pass, leaving);
        }

        /// <summary>Nobody is connected any more (the media server started again).</summary>
        public void Forget()
        {
            lock (gate)
            {
                foreach (var state in open.Values)
                    state.Leaving?.Cancel();
                open.Clear();
            }
        }

        private async Task LeaveLaterAsync(MediaPass pass, CancellationTokenSource leaving)
        {
            try
            {
                await Task.Delay(LeaveAfter, leaving.Token);
            }
            catch (OperationCanceledException)
            {
                return; // back meanwhile
            }
            lock (gate)
            {
                if (!open.TryGetValue(pass, out var state) || state.Leaving != leaving || state.Connections > 0)
                    return;
                open.Remove(pass);
            }
            await RecordAsync(service => service.LeftAsync(pass));
        }

        private async Task RecordAsync(Func<IMeetingService, Task> record)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await record(scope.ServiceProvider.GetRequiredService<IMeetingService>());
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "A meeting's coming or going could not be recorded.");
            }
        }
    }
}
