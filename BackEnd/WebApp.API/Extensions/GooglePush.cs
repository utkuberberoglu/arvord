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
    /// Android phones' pushes, through Google's Firebase Cloud Messaging (FCM HTTP v1; our own code, no package; user
    /// decision 2026-10-28). The company's Firebase project: App_Data/push/fcm.json, the service account file Firebase
    /// gives (project_id, client_email, private_key). The server signs a short request (RS256 JWT) for an access token,
    /// kept until a little before it ends. Only data goes - the app shows the notification itself after fetching the text
    /// (a silent one only takes notifications away) - high priority for an alert, so a sleeping phone wakes for it.
    /// </summary>
    public sealed class GooglePush : IPushSender, IDisposable
    {
        private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
        private readonly string? projectId;
        private readonly string? clientEmail;
        private readonly string tokenUri = "https://oauth2.googleapis.com/token";
        private readonly RSA? key;
        private readonly HttpClient http;
        private readonly ILogger<GooglePush> logger;
        private string? accessToken;
        private DateTime accessUntil;

        public GooglePush(IWebHostEnvironment environment, IOptions<PushOption> options, ILogger<GooglePush> logger)
        {
            this.logger = logger;
            http = PushQueue.ClientFor(options);
            var file = Path.Combine(PushQueue.KeyFolder(environment), "fcm.json");
            if (!File.Exists(file))
                return;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                var root = document.RootElement;
                projectId = root.GetProperty("project_id").GetString();
                clientEmail = root.GetProperty("client_email").GetString();
                if (root.TryGetProperty("token_uri", out var uri) && uri.GetString() is { Length: > 0 } given)
                    tokenUri = given;
                key = RSA.Create();
                key.ImportFromPem(root.GetProperty("private_key").GetString());
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "App_Data/push/fcm.json could not be read: Android phones get no pushes.");
                projectId = null;
            }
        }

        public DevicePlatform Platform => DevicePlatform.Android;

        public bool IsOn => projectId is not null && clientEmail is not null && key is not null;

        public async Task<PushOutcome> SendAsync(string deviceToken, PushNote note, CancellationToken cancel)
        {
            var data = new Dictionary<string, string>(note.Ids) { ["kind"] = note.Kind, ["thread"] = note.Thread };
            if (note.Fallback is not null)
                data["fallback"] = note.Fallback;
            if (note.Silent)
                data["silent"] = "1";
            var body = new
            {
                message = new
                {
                    token = deviceToken,
                    data,
                    android = new { priority = note.Silent ? "NORMAL" : "HIGH", ttl = "86400s" }
                }
            };
            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{projectId}/messages:send")
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessTokenAsync(cancel));
            using var response = await http.SendAsync(request, cancel);
            if (response.IsSuccessStatusCode)
                return PushOutcome.Sent;
            var text = await response.Content.ReadAsStringAsync(cancel);
            if (response.StatusCode == HttpStatusCode.NotFound || text.Contains("UNREGISTERED", StringComparison.Ordinal))
                return PushOutcome.Gone;
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                accessToken = null;
            logger.LogWarning("Google refused a push ({Status}): {Body}", (int)response.StatusCode, text.Length > 300 ? text[..300] : text);
            return PushOutcome.Failed;
        }

        private async Task<string> AccessTokenAsync(CancellationToken cancel)
        {
            var now = DateTime.UtcNow;
            if (accessToken is not null && now < accessUntil)
                return accessToken;
            var issued = new DateTimeOffset(now).ToUnixTimeSeconds();
            var header = PushQueue.Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
            var claims = PushQueue.Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { iss = clientEmail, scope = Scope, aud = tokenUri, iat = issued, exp = issued + 3600 }));
            var signature = key!.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var response = await http.PostAsync(tokenUri, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = $"{header}.{claims}.{PushQueue.Base64Url(signature)}"
            }), cancel);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancel));
            var lifetime = document.RootElement.TryGetProperty("expires_in", out var expires) ? expires.GetInt32() : 3600;
            accessUntil = now.AddSeconds(Math.Max(60, lifetime - 300));
            return accessToken = document.RootElement.GetProperty("access_token").GetString()!;
        }

        public void Dispose()
        {
            key?.Dispose();
            http.Dispose();
        }
    }
}
