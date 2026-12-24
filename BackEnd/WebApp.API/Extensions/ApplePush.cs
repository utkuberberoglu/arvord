using App.Application.Features.Push;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// iPhones' pushes, straight to Apple (APNs over HTTP/2; our own code, no package; user decision 2026-10-28). The
    /// company's key: App_Data/push/apns.p8 (the .p8 file Apple gives once) and apns.json { "keyId", "teamId",
    /// "bundleId", "sandbox" } - sandbox only for apps run from Xcode. Every request is signed with a short token
    /// (ES256 JWT) made from the key, renewed every 40 minutes (Apple takes one for an hour).
    /// An alert carries a plain text and lets the app's notification extension fetch the real one (mutable-content);
    /// a silent push only wakes the app (content-available).
    /// </summary>
    public sealed class ApplePush : IPushSender, IDisposable
    {
        private sealed record Settings(string KeyId, string TeamId, string BundleId, bool Sandbox);

        private static readonly TimeSpan TokenLife = TimeSpan.FromMinutes(40);
        private readonly Settings? settings;
        private readonly ECDsa? key;
        private readonly HttpClient http;
        private readonly ILogger<ApplePush> logger;
        private string? token;
        private DateTime tokenAt;

        public ApplePush(IWebHostEnvironment environment, IOptions<PushOption> options, ILogger<ApplePush> logger)
        {
            this.logger = logger;
            http = PushQueue.ClientFor(options);
            var folder = PushQueue.KeyFolder(environment);
            var json = Path.Combine(folder, "apns.json");
            var p8 = Path.Combine(folder, "apns.p8");
            if (!File.Exists(json) || !File.Exists(p8))
                return;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(json));
                var root = document.RootElement;
                settings = new Settings(Text(root, "keyId"), Text(root, "teamId"), Text(root, "bundleId"),
                    root.TryGetProperty("sandbox", out var sandbox) && sandbox.ValueKind == JsonValueKind.True);
                key = ECDsa.Create();
                key.ImportFromPem(File.ReadAllText(p8));
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "App_Data/push/apns.json or apns.p8 could not be read: iPhones get no pushes.");
                settings = null;
            }
        }

        public DevicePlatform Platform => DevicePlatform.iOS;

        public bool IsOn => settings is not null;

        public async Task<PushOutcome> SendAsync(string deviceToken, PushNote note, CancellationToken cancel)
        {
            var host = settings!.Sandbox ? "https://api.sandbox.push.apple.com" : "https://api.push.apple.com";
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{host}/3/device/{deviceToken}")
            {
                Version = HttpVersion.Version20,
                VersionPolicy = HttpVersionPolicy.RequestVersionExact,
                Content = new StringContent(JsonSerializer.Serialize(Payload(note)), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("bearer", Token());
            request.Headers.TryAddWithoutValidation("apns-topic", settings.BundleId);
            request.Headers.TryAddWithoutValidation("apns-push-type", note.Silent ? "background" : "alert");
            request.Headers.TryAddWithoutValidation("apns-priority", note.Silent ? "5" : "10");
            using var response = await http.SendAsync(request, cancel);
            if (response.IsSuccessStatusCode)
                return PushOutcome.Sent;
            var reason = ReasonOf(await response.Content.ReadAsStringAsync(cancel));
            if (response.StatusCode == HttpStatusCode.Gone || reason is "BadDeviceToken" or "Unregistered" or "DeviceTokenNotForTopic")
                return PushOutcome.Gone;
            if (reason is "ExpiredProviderToken" or "InvalidProviderToken")
                token = null;
            logger.LogWarning("Apple refused a push ({Status} {Reason}).", (int)response.StatusCode, reason);
            return PushOutcome.Failed;
        }

        // aps is Apple's part; bpm ours: the kind and ids the app fetches the text with.
        private static Dictionary<string, object> Payload(PushNote note)
        {
            var ours = new Dictionary<string, string>(note.Ids) { ["kind"] = note.Kind, ["thread"] = note.Thread };
            var aps = note.Silent
                ? new Dictionary<string, object> { ["content-available"] = 1 }
                : new Dictionary<string, object>
                {
                    ["alert"] = new Dictionary<string, string> { ["body"] = note.Fallback ?? string.Empty },
                    ["sound"] = "default",
                    ["mutable-content"] = 1,
                    ["thread-id"] = note.Thread
                };
            return new Dictionary<string, object> { ["aps"] = aps, ["bpm"] = ours };
        }

        private string Token()
        {
            var now = DateTime.UtcNow;
            if (token is not null && now - tokenAt < TokenLife)
                return token;
            var header = PushQueue.Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "ES256", kid = settings!.KeyId }));
            var claims = PushQueue.Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { iss = settings.TeamId, iat = new DateTimeOffset(now).ToUnixTimeSeconds() }));
            var signature = key!.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256);
            tokenAt = now;
            return token = $"{header}.{claims}.{PushQueue.Base64Url(signature)}";
        }

        private static string? ReasonOf(string body)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                return document.RootElement.TryGetProperty("reason", out var reason) ? reason.GetString() : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string Text(JsonElement root, string name) =>
            root.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text
                ? text : throw new InvalidOperationException($"apns.json has no \"{name}\".");

        public void Dispose()
        {
            key?.Dispose();
            http.Dispose();
        }
    }
}
