using App.Application.Contracts.Persistence;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using App.Application.Features.Realtime;
using Microsoft.AspNetCore.DataProtection;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The live connections of the open screens (user decision 2026-10-15), in this server's memory: who is connected and
    /// a send queue per connection. Services call Send after their change is saved; the event is written to every
    /// connection of the people it is for. A connection that cannot keep up is closed: the screen reconnects and fetches
    /// what it missed through the API (which has it all). Who is online (IPresence) is who has a connection here; who came
    /// and went is told to everyone connected, gathered (RealtimeNews.Presence). Several servers later: behind IRealtime
    /// and IPresence, nothing else changes.
    /// </summary>
    public sealed class RealtimeHub : IRealtime, IPresence, IDisposable
    {
        // Events waiting for one connection; a screen this far behind is closed rather than fed late.
        private const int QueueLength = 256;
        // Who came and went is told at most this often, all of them in one event: when every screen reconnects at once
        // (the server restarted), each gets one event, not one per person.
        private static readonly TimeSpan PresenceEvery = TimeSpan.FromSeconds(2);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Connection>> people = new();
        // The people whose first connection opened or last one closed since the last presence event.
        private readonly ConcurrentDictionary<Guid, byte> moved = new();
        // What each person online did last (a page tells it, at most once a minute), whether they are idle now, and what
        // they chose (read when their first connection opens; changed by Choose).
        private readonly ConcurrentDictionary<Guid, DateTime> lastActive = new();
        private readonly ConcurrentDictionary<Guid, byte> idle = new();
        private readonly ConcurrentDictionary<Guid, Availability?> chosen = new();
        // What a page sends when the person does something.
        private static readonly byte[] Active = "active"u8.ToArray();
        private readonly Timer presenceTimer;
        private readonly ILogger<RealtimeHub> logger;
        private readonly IOptions<ChatOption> options;

        public RealtimeHub(ILogger<RealtimeHub> logger, IOptions<ChatOption> options)
        {
            this.logger = logger;
            this.options = options;
            presenceTimer = new Timer(_ => TellPresence(), null, PresenceEvery, PresenceEvery);
        }

        public void Send(IEnumerable<Guid> userIds, RealtimeEvent news)
        {
            var message = JsonSerializer.SerializeToUtf8Bytes(new { type = news.Type, data = news.Data }, Json);
            foreach (var userId in userIds.Distinct())
                if (people.TryGetValue(userId, out var connections))
                    foreach (var connection in connections.Values)
                        connection.Enqueue(message);
        }

        public bool IsOnline(Guid userId) => people.TryGetValue(userId, out var connections) && !connections.IsEmpty;

        public IReadOnlyCollection<Guid> Online() => people.Where(p => !p.Value.IsEmpty).Select(p => p.Key).ToList();

        public bool IsActive(Guid userId) => IsOnline(userId) && !idle.ContainsKey(userId);

        public string StatusOf(Guid userId) =>
            PresenceStatus.Of(IsOnline(userId), idle.ContainsKey(userId), chosen.GetValueOrDefault(userId));

        public void Choose(Guid userId, Availability? availability)
        {
            if (!IsOnline(userId))
                return; // read again when they connect
            chosen[userId] = availability;
            moved[userId] = 0;
        }

        /// <summary>
        /// Holds one open connection of the person until it closes; the screen sends only "active" on it (the person did
        /// something). availability: what they chose, read as the connection opened.
        /// </summary>
        public async Task RunAsync(WebSocket socket, Guid userId, Availability? availability, CancellationToken aborted)
        {
            var connection = new Connection(socket);
            var connections = people.GetOrAdd(userId, _ => new ConcurrentDictionary<Guid, Connection>());
            if (connections.IsEmpty)
                moved[userId] = 0;
            chosen[userId] = availability;
            Touch(userId); // opening a page is doing something
            connections[connection.Id] = connection;
            try
            {
                var sending = connection.SendAsync(aborted);
                await ReceiveUntilClosedAsync(socket, () => Touch(userId), aborted);
                connection.Complete();
                await sending;
            }
            catch (Exception e) when (e is WebSocketException or OperationCanceledException or ChannelClosedException)
            {
                // the screen went away or fell behind: it reconnects
            }
            finally
            {
                connections.TryRemove(connection.Id, out _);
                if (connections.IsEmpty)
                    moved[userId] = 0;
            }
        }

        private void Touch(Guid userId)
        {
            lastActive[userId] = DateTime.UtcNow;
            if (idle.TryRemove(userId, out _))
                moved[userId] = 0;
        }

        // The people online who have done nothing for Chat:AwayMinutes become idle (Away, unless they chose otherwise).
        private void NoteIdle()
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-Math.Max(1, options.Value.AwayMinutes));
            foreach (var (userId, at) in lastActive)
            {
                if (!IsOnline(userId))
                {
                    lastActive.TryRemove(userId, out _);
                    idle.TryRemove(userId, out _);
                    chosen.TryRemove(userId, out _);
                }
                else if (at < cutoff && idle.TryAdd(userId, 0))
                    moved[userId] = 0;
            }
        }

        // Who came and went since the last time, to everyone connected; their state is read now (a person who closed one
        // tab and opened another meanwhile is still online).
        private void TellPresence()
        {
            try
            {
                NoteIdle();
                if (moved.IsEmpty)
                    return;
                var ids = moved.Keys.ToList();
                foreach (var id in ids)
                    moved.TryRemove(id, out _);
                var statuses = ids.ToDictionary(id => id.ToString(), StatusOf);
                Send(people.Keys, new RealtimeEvent(RealtimeNews.Presence, new { statuses }));
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Presence could not be told; it is told with the next change.");
            }
        }

        public void Dispose() => presenceTimer.Dispose();

        private static async Task ReceiveUntilClosedAsync(WebSocket socket, Action active, CancellationToken aborted)
        {
            var buffer = new byte[1024];
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, aborted);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    return;
                }
                if (result.MessageType == WebSocketMessageType.Text && buffer.AsSpan(0, result.Count).SequenceEqual(Active))
                    active();
            }
        }

        private sealed class Connection(WebSocket socket)
        {
            private readonly Channel<byte[]> queue = Channel.CreateBounded<byte[]>(
                new BoundedChannelOptions(QueueLength) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

            public Guid Id { get; } = Guid.NewGuid();

            public void Enqueue(byte[] message)
            {
                if (queue.Writer.TryWrite(message))
                    return;
                queue.Writer.TryComplete();
                socket.Abort();
            }

            public void Complete() => queue.Writer.TryComplete();

            public async Task SendAsync(CancellationToken aborted)
            {
                await foreach (var message in queue.Reader.ReadAllAsync(aborted))
                    await socket.SendAsync(message, WebSocketMessageType.Text, true, aborted);
            }
        }
    }

    /// <summary>
    /// The ticket a live connection opens with (a browser cannot send who it is when it opens a WebSocket): signed with
    /// ASP.NET Core Data Protection like the file links, carrying the person's Id, good for a minute.
    /// </summary>
    public sealed class RealtimeTickets(IDataProtectionProvider protection) : IRealtimeTickets
    {
        // Only to open the connection: it is used at once.
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
        private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("BPM.Realtime.Tickets").ToTimeLimitedDataProtector();

        public string IssueFor(Guid userId) => protector.Protect(userId.ToString("N"), Lifetime);

        public Guid? UserOf(string? ticket)
        {
            if (string.IsNullOrWhiteSpace(ticket))
                return null;
            try
            {
                return Guid.TryParseExact(protector.Unprotect(ticket), "N", out var id) ? id : null;
            }
            catch (CryptographicException)
            {
                return null; // not ours, changed or expired
            }
        }
    }

    public static class RealtimeEndpoints
    {
        /// <summary>The live connection's endpoint (RealtimeService.SocketPath): a WebSocket opened with a ticket.</summary>
        public static WebApplication MapRealtime(this WebApplication app)
        {
            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
            app.Map(RealtimeService.SocketPath, async (HttpContext context, RealtimeHub hub, IRealtimeTickets tickets, IUserRepository users) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
                if (tickets.UserOf(context.Request.Query["ticket"].ToString()) is not Guid userId)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                var availability = users.Where(u => u.Id == userId).Select(u => u.Availability).FirstOrDefault();
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                await hub.RunAsync(socket, userId, availability, context.RequestAborted);
            }).ExcludeFromDescription().AllowAnonymous(); // its own ticket: a WebSocket cannot send the access token
            return app;
        }
    }
}
