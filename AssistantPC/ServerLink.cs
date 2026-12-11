using ArvordAI.Protocol;
using System.Net;
using System.Net.WebSockets;
using System.Text.Json;

namespace ArvordAI
{
    /// <summary>
    /// The connection out to the Arvord server: one WebSocket on its HTTPS address, with this computer's key. It connects
    /// again by itself when it breaks - waiting 2 seconds, then longer, up to a minute - until the service stops, or the
    /// server no longer knows the key (the computer was removed).
    /// </summary>
    internal sealed class ServerLink(Config config, string key, Action<string, JsonElement> onMessage, Action<bool, string?> onConnection)
    {
        private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);
        private readonly SemaphoreSlim sending = new(1, 1);
        private ClientWebSocket? socket;

        public bool Connected => socket?.State == WebSocketState.Open;

        /// <summary>Connects and keeps connecting; false when the server refused the key (the computer was removed).</summary>
        public async Task<bool> RunAsync(Func<Task> onOpen, CancellationToken stop)
        {
            var wait = FirstWait;
            while (!stop.IsCancellationRequested)
            {
                using var ws = new ClientWebSocket();
                ws.Options.SetRequestHeader("Authorization", MachineProtocol.AuthorizationOf(config.MachineId, key));
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
                ws.Options.CollectHttpResponseDetails = true;
                try
                {
                    await ws.ConnectAsync(SocketUri(config.Server), stop);
                    socket = ws;
                    wait = FirstWait;
                    onConnection(true, null);
                    await onOpen();
                    await ReceiveAsync(ws, stop);
                    if (!stop.IsCancellationRequested)
                        onConnection(false, Texts.Of("serverClosed"));
                }
                catch (WebSocketException) when (ws.HttpStatusCode == HttpStatusCode.Unauthorized)
                {
                    onConnection(false, Texts.Of("removedByServer"));
                    return false;
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception e) when (e is WebSocketException or HttpRequestException or IOException or OperationCanceledException)
                {
                    onConnection(false, Reason(e));
                }
                finally
                {
                    socket = null;
                }
                try
                {
                    await Task.Delay(wait, stop);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                wait = TimeSpan.FromTicks(Math.Min(wait.Ticks * 2, LongestWait.Ticks));
            }
            return true;
        }

        /// <summary>Sends a message while connected (otherwise it is dropped: the state is sent again on connecting).</summary>
        public async Task SendAsync(byte[] message)
        {
            var ws = socket;
            if (ws is null || ws.State != WebSocketState.Open)
                return;
            await sending.WaitAsync();
            try
            {
                await ws.SendAsync(message, WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException)
            {
                // it went: the receive side notices and connects again
            }
            finally
            {
                sending.Release();
            }
        }

        private async Task ReceiveAsync(ClientWebSocket ws, CancellationToken stop)
        {
            var buffer = new byte[16 * 1024];
            using var message = new MemoryStream();
            while (ws.State == WebSocketState.Open)
            {
                var result = await ws.ReceiveAsync(buffer, stop);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    return;
                }
                message.Write(buffer, 0, result.Count);
                if (message.Length > MachineProtocol.MaxMessageBytes)
                    throw new IOException(Texts.Of("messageTooLong"));
                if (!result.EndOfMessage)
                    continue;
                if (result.MessageType == WebSocketMessageType.Text && MachineProtocol.Read(message.ToArray()) is { } read)
                    onMessage(read.Type, read.Data);
                message.SetLength(0);
            }
        }

        private static Uri SocketUri(string server) =>
            new(string.Concat("wss://", new Uri(server).Authority, MachineProtocol.SocketPath));

        // Why it could not connect, in a few words for the window and the administrators' page.
        private static string Reason(Exception e)
        {
            var inner = e;
            while (inner.InnerException is not null)
                inner = inner.InnerException;
            var text = inner.Message.Trim().TrimEnd('.');
            return text.Length == 0 ? Texts.Of("connectionFailed") : text + ".";
        }
    }
}
