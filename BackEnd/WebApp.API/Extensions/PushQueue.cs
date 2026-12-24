using App.Application.Features.Push;
using App.Application.Features.Realtime;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;
using System.Threading.Channels;

namespace CleanApp.API.Extensions
{
    /// <summary>What Apple or Google said about one push.</summary>
    public enum PushOutcome
    {
        Sent,
        /// <summary>The token is no longer an app's (uninstalled, signed out): its row goes.</summary>
        Gone,
        Failed
    }

    /// <summary>One service that carries pushes to one kind of phone (Apple's for iPhones, Google's for Android).</summary>
    public interface IPushSender
    {
        DevicePlatform Platform { get; }
        /// <summary>Its keys are in App_Data/push.</summary>
        bool IsOn { get; }
        Task<PushOutcome> SendAsync(string token, PushNote note, CancellationToken cancel);
    }

    /// <summary>
    /// The pushes, sent in the background (IPush): a service tells it after its change is saved and goes on; here the
    /// people's phones are found (PushTargets: which rows count), the ones using the product on a screen right now are
    /// left out for the alerts (they see it there), and each phone gets it from its own service. A token Apple or Google
    /// no longer knows is forgotten. A full queue drops the oldest - a push is a nudge, the content is on the server.
    /// </summary>
    public sealed class PushQueue(IEnumerable<IPushSender> senders, IPresence presence, IServiceScopeFactory scopes, ILogger<PushQueue> logger)
        : BackgroundService, IPush
    {
        private readonly Channel<(Guid[] Users, PushNote Note)> queue =
            Channel.CreateBounded<(Guid[], PushNote)>(new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
        private readonly Dictionary<DevicePlatform, IPushSender> on = senders.Where(s => s.IsOn).ToDictionary(s => s.Platform);

        public bool IsOn => on.Count > 0;

        public void Tell(IEnumerable<Guid> userIds, PushNote note)
        {
            if (!IsOn)
                return;
            var users = userIds.Distinct().ToArray();
            if (users.Length > 0)
                queue.Writer.TryWrite((users, note));
        }

        public override Task StartAsync(CancellationToken cancellationToken)
        {
            if (IsOn)
                logger.LogInformation("Push notifications are on for {Platforms}.", string.Join(", ", on.Keys));
            else
                logger.LogWarning("Push notifications are off: no keys in App_Data/push (Mobile/README.md says how to add them).");
            return base.StartAsync(cancellationToken);
        }

        protected override async Task ExecuteAsync(CancellationToken stopping)
        {
            await foreach (var (users, note) in queue.Reader.ReadAllAsync(stopping))
            {
                try
                {
                    var told = note.WhenAway ? users.Where(id => !presence.IsActive(id)).ToArray() : users;
                    if (told.Length == 0)
                        continue;
                    using var scope = scopes.CreateScope();
                    var targets = scope.ServiceProvider.GetRequiredService<IPushTargets>();
                    foreach (var target in await targets.OfAsync(told, DateTime.UtcNow))
                    {
                        if (!on.TryGetValue(target.Platform, out var sender))
                            continue;
                        if (await sender.SendAsync(target.Token, note, stopping) == PushOutcome.Gone)
                            await targets.ForgetAsync(target.Token);
                    }
                }
                catch (Exception exception) when (!stopping.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "A push notification ({Kind}) could not be sent.", note.Kind);
                }
            }
        }

        /// <summary>The folder the keys are in.</summary>
        public static string KeyFolder(IWebHostEnvironment environment) => Path.Combine(environment.ContentRootPath, "App_Data", "push");

        /// <summary>The connection to Apple and Google: HTTP/2, through the customer's proxy when there is one (Push:Proxy).</summary>
        public static HttpClient ClientFor(IOptions<PushOption> options) => new(new SocketsHttpHandler
        {
            Proxy = string.IsNullOrWhiteSpace(options.Value.Proxy) ? null : new WebProxy(options.Value.Proxy),
            UseProxy = !string.IsNullOrWhiteSpace(options.Value.Proxy),
            PooledConnectionLifetime = TimeSpan.FromMinutes(15)
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        /// <summary>A JWT part: base64url without padding.</summary>
        public static string Base64Url(ReadOnlySpan<byte> bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
