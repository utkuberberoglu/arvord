using App.Application.Features.Realtime;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace App.Testing
{
    /// <summary>One piece of live news as a screen gets it: { type, data }.</summary>
    public sealed record News(string Type, JsonElement Data)
    {
        public Guid? Id(string name) => Data.TryGetProperty(name, out var value) && value.TryGetGuid(out var id) ? id : null;
    }

    /// <summary>
    /// A person's live connection, opened as a screen opens it (a ticket from api/Realtime/Ticket, then the socket): it keeps
    /// every piece of news that arrives, so a test can say who heard what - and who heard nothing.
    /// </summary>
    public sealed class Live : IAsyncDisposable
    {
        private readonly WebSocket socket;
        private readonly ConcurrentQueue<News> heard = new();
        private readonly CancellationTokenSource stop = new();
        private readonly Task reading;

        private Live(WebSocket socket)
        {
            this.socket = socket;
            reading = Task.Run(ReadAsync);
        }

        public static async Task<Live> OpenAsync(ApiHost host, Person person)
        {
            var ticket = (await person.Api.Post<RealtimeTicketDto>("api/Realtime/Ticket")).Ok();
            var address = new Uri(new Uri("ws://localhost/"), ticket.Url.TrimStart('/'));
            var socket = await host.Server.CreateWebSocketClient().ConnectAsync(address, CancellationToken.None);
            return new Live(socket);
        }

        public IReadOnlyList<News> Heard => [.. heard];

        /// <summary>The first news of the type (that matches) within the time; null when none came.</summary>
        public async Task<News?> WaitForAsync(string type, Func<News, bool>? matches = null, int milliseconds = 5000)
        {
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (DateTime.UtcNow < until)
            {
                if (heard.FirstOrDefault(n => n.Type == type && (matches is null || matches(n))) is { } found)
                    return found;
                await Task.Delay(50);
            }
            return null;
        }

        private async Task ReadAsync()
        {
            var buffer = new byte[64 * 1024];
            try
            {
                // After this side's close (CloseSent) it reads on until the server's close answers it.
                while (socket.State is WebSocketState.Open or WebSocketState.CloseSent && !stop.IsCancellationRequested)
                {
                    using var message = new MemoryStream();
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await socket.ReceiveAsync(buffer, stop.Token);
                        message.Write(buffer, 0, part.Count);
                    }
                    while (!part.EndOfMessage && part.MessageType != WebSocketMessageType.Close);
                    if (part.MessageType == WebSocketMessageType.Close)
                        return;
                    using var document = JsonDocument.Parse(Encoding.UTF8.GetString(message.ToArray()));
                    var root = document.RootElement;
                    if (root.TryGetProperty("type", out var type))
                        heard.Enqueue(new News(type.GetString() ?? string.Empty,
                            root.TryGetProperty("data", out var data) ? data.Clone() : default));
                }
            }
            catch (Exception) when (stop.IsCancellationRequested || socket.State != WebSocketState.Open)
            {
                // closed
            }
        }

        // As a browser closes a page: its close first, then the server's answer is waited for (a short while), so the server
        // ends the connection the normal way instead of writing into a socket that is gone.
        public async ValueTask DisposeAsync()
        {
            try
            {
                if (socket.State == WebSocketState.Open)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
            }
            catch (Exception)
            {
                // the host may be going already
            }
            await Task.WhenAny(reading, Task.Delay(2000));
            stop.Cancel();
            try
            {
                await reading;
            }
            catch (Exception)
            {
                // a socket closed under the reader
            }
            socket.Dispose();
        }
    }
}
