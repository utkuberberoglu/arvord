using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace App.Testing
{
    /// <summary>One call's answer: its status, the envelope's data and messages (ServiceResult), the body as it came.</summary>
    public sealed record Answer<T>(HttpStatusCode Status, T? Data, IReadOnlyList<string> Errors, string Body)
    {
        public bool IsSuccess => (int)Status is >= 200 and < 300;

        /// <summary>The data of a call that has to succeed; a failed one stops the test with the server's own words.</summary>
        public T Ok() => IsSuccess ? Data! : throw new ApiCallFailed($"Expected success, got {(int)Status} {Status}: {Describe()}");

        /// <summary>The call has to be refused with this status (its messages are returned, for the test to check).</summary>
        public IReadOnlyList<string> Refused(HttpStatusCode expected) => Status == expected ? Errors
            : throw new ApiCallFailed($"Expected {(int)expected} {expected}, got {(int)Status} {Status}: {Describe()}");

        private string Describe() => Errors.Count > 0 ? string.Join("; ", Errors) : Body.Length > 400 ? Body[..400] : Body;
    }

    public sealed class ApiCallFailed(string message) : Exception(message);

    /// <summary>
    /// Calls the API as one person (their access token) or as nobody: JSON as the screens send it, the answer's envelope
    /// unwrapped. Paths as the screens write them: "api/Chat/Channels". As the apps do, an access token that has run out
    /// (Auth:AccessMinutes) is renewed with the session's refresh token once and the call sent again.
    /// </summary>
    public sealed class Api(HttpClient http, string? token, Func<Task<string?>>? renew = null)
    {
        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private string? token = token;

        public string? Token => token;

        public Task<Answer<T>> Get<T>(string path) => Send<T>(HttpMethod.Get, path, null);

        public Task<Answer<T>> Post<T>(string path, object? body = null) => Send<T>(HttpMethod.Post, path, () => JsonBody(body));

        public Task<Answer<T>> Put<T>(string path, object? body = null) => Send<T>(HttpMethod.Put, path, () => JsonBody(body));

        public Task<Answer<T>> Delete<T>(string path) => Send<T>(HttpMethod.Delete, path, null);

        /// <summary>A file sent as a page's file input sends it (multipart, the field "file"), read from the bytes as it goes.</summary>
        public Task<Answer<T>> PostFile<T>(string path, string fileName, byte[] content) => Send<T>(HttpMethod.Post, path, () =>
        {
            var file = new StreamContent(new MemoryStream(content, writable: false));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return new MultipartFormDataContent { { file, "file", fileName } };
        });

        private static HttpContent JsonBody(object? body) => JsonContent.Create(body ?? new { }, options: Json);

        /// <summary>A JSON body sent as these bytes with its own headers (a code host's hook: its signature is over the bytes).</summary>
        public async Task<Answer<T>> PostBytes<T>(string path, byte[] body, IReadOnlyDictionary<string, string> headers)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            foreach (var (name, value) in headers)
                request.Headers.TryAddWithoutValidation(name, value);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();
            var (data, errors) = Envelope<T>(text);
            return new Answer<T>(response.StatusCode, data, errors, text);
        }

        /// <summary>The raw response, for what is not JSON (a file, a page).</summary>
        public async Task<HttpResponseMessage> Raw(HttpMethod method, string path)
        {
            using var request = new HttpRequestMessage(method, path);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await http.SendAsync(request);
        }

        // content: made again for each send (a renewed call sends it once more).
        private async Task<Answer<T>> Send<T>(HttpMethod method, string path, Func<HttpContent>? content)
        {
            var answer = await SendOnce<T>(method, path, content);
            if (answer.Status == HttpStatusCode.Unauthorized && renew is not null && token is not null
                && !path.StartsWith("api/Auth/", StringComparison.OrdinalIgnoreCase) && await renew() is string fresh)
            {
                token = fresh;
                answer = await SendOnce<T>(method, path, content);
            }
            return answer;
        }

        private async Task<Answer<T>> SendOnce<T>(HttpMethod method, string path, Func<HttpContent>? content)
        {
            using var request = new HttpRequestMessage(method, path);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (content is not null)
                request.Content = content();
            using var response = await http.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();
            var (data, errors) = Envelope<T>(text);
            return new Answer<T>(response.StatusCode, data, errors, text);
        }

        // { "data": ..., "errorMessage": [...] } - or anything else (a framework's own 4xx), kept in Body.
        private static (T? Data, IReadOnlyList<string> Errors) Envelope<T>(string text)
        {
            if (text.Length == 0)
                return (default, []);
            try
            {
                using var document = JsonDocument.Parse(text);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    return (default, []);
                var root = document.RootElement;
                var errors = root.TryGetProperty("errorMessage", out var list) && list.ValueKind == JsonValueKind.Array
                    ? list.EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList()
                    : [];
                if (!root.TryGetProperty("data", out var data) || data.ValueKind == JsonValueKind.Null)
                    return (default, errors);
                return (data.Deserialize<T>(Json), errors);
            }
            catch (JsonException)
            {
                return (default, []);
            }
        }
    }

    /// <summary>A signed-in person of a test: who they are, their password (to sign in again) and their way into the API.</summary>
    public sealed record Person(Guid Id, string Email, string Name, string Password, Api Api);
}
