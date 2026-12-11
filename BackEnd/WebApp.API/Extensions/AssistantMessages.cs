using System.Text;
using System.Text.Json;

namespace ArvordAI.Protocol
{
    /// <summary>
    /// The conversation between the assistant's computer (the Arvord AI app, AssistantPC/) and this server (user decision
    /// 2026-11-07). One file compiled into both: the API and the app (AssistantPC/ArvordAI.csproj links it), so neither can
    /// say what the other does not read. The computer connects out to the server - a WebSocket on its HTTPS address, with its
    /// key - and every message is one JSON text { "type": ..., "data": ... }. Version 1: a field is only ever added.
    /// Only plain .NET types here: the app has nothing else of the product.
    /// </summary>
    public static class MachineProtocol
    {
        public const int Version = 1;
        public const string SocketPath = "/api/Assistant/Socket";
        public const string PairPath = "/api/Assistant/Pair";
        public const string LeavePath = "/api/Assistant/Leave";
        /// <summary>The app on the server: an administrator downloads it, a computer updates itself from it.</summary>
        public const string AppPath = "/downloads/ArvordAI.exe";
        /// <summary>How the computer says who it is: "Authorization: Machine {id:N}.{key}".</summary>
        public const string Scheme = "Machine";
        public const string CodePrefix = "ARV1.";
        /// <summary>The longest message either side reads; a question with its facts is far below it.</summary>
        public const int MaxMessageBytes = 1024 * 1024;

        // The computer's messages.
        public const string Hello = "hello", Status = "status", Piece = "piece", Done = "done", Request = "request";
        // The server's messages.
        public const string Welcome = "welcome", Ask = "ask", Cancel = "cancel", Remove = "remove", Bye = "bye", Refused = "refused";

        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public static byte[] Write<T>(string type, T data) => JsonSerializer.SerializeToUtf8Bytes(new MachineEnvelope<T>(type, data), Json);

        /// <summary>A message's type and its data; null when it is not one.</summary>
        public static (string Type, JsonElement Data)? Read(ReadOnlySpan<byte> message)
        {
            try
            {
                using var json = JsonDocument.Parse(message.ToArray());
                var root = json.RootElement;
                return root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                    && root.TryGetProperty("data", out var data)
                    ? (type.GetString()!, data.Clone())
                    : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public static T? DataOf<T>(JsonElement data) where T : class
        {
            try
            {
                return data.Deserialize<T>(Json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>The code an administrator copies: the server's address and the sealed pairing part, as one line.</summary>
        public static string CodeOf(string address, string sealedPart) =>
            CodePrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(address.TrimEnd('/') + "\n" + sealedPart))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>The address and the sealed part of a code; null when it is not one.</summary>
        public static (string Address, string Sealed)? ReadCode(string? code)
        {
            var text = (code ?? string.Empty).Trim();
            if (!text.StartsWith(CodePrefix, StringComparison.Ordinal))
                return null;
            var body = text[CodePrefix.Length..].Replace('-', '+').Replace('_', '/');
            body = body.PadRight(body.Length + (4 - body.Length % 4) % 4, '=');
            try
            {
                var parts = Encoding.UTF8.GetString(Convert.FromBase64String(body)).Split('\n');
                return parts is [var address, var sealedPart] && address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    && sealedPart.Length > 0
                    ? (address, sealedPart)
                    : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        public static string AuthorizationOf(Guid machineId, string key) => $"{Scheme} {machineId:N}.{key}";

        /// <summary>Who a computer says it is (its Authorization header); null when it says nothing usable.</summary>
        public static (Guid MachineId, string Key)? ReadAuthorization(string? header)
        {
            var text = (header ?? string.Empty).Trim();
            if (!text.StartsWith(Scheme + " ", StringComparison.Ordinal))
                return null;
            var parts = text[(Scheme.Length + 1)..].Split('.', 2);
            return parts is [var id, var key] && Guid.TryParseExact(id, "N", out var machineId) && key.Length > 0
                ? (machineId, key)
                : null;
        }
    }

    public sealed record MachineEnvelope<T>(string Type, T Data);

    // ---- From the computer ---------------------------------------------------------------------------------------------

    /// <summary>The first message: what the computer is. App: the app's version. Memory and disk in GB.</summary>
    public sealed record MachineHello(string App, string Name, double MemoryGb, List<MachineGpu> Gpus, double DiskFreeGb);

    public sealed record MachineGpu(string Name, double? MemoryGb);

    /// <summary>
    /// What the computer is doing, whenever it changes: Ollama's version (null: not running), the models on its disk, the
    /// model loaded and ready to answer, a download on its way, what went wrong (null: nothing).
    /// </summary>
    public sealed record MachineStatus(string? Ollama, List<MachineModel> Models, string? Ready, MachinePull? Pull, string? Problem);

    public sealed record MachineModel(string Name, double SizeGb);

    public sealed record MachinePull(string Model, long Completed, long Total);

    /// <summary>More of an answer: the words written since the last piece.</summary>
    public sealed record MachinePiece(string AskId, string Text);

    /// <summary>An answer ended: well (Problem null; how fast the model wrote), or not.</summary>
    public sealed record MachineDone(string AskId, string? Problem, double? TokensPerSecond);

    /// <summary>
    /// What the person at the computer asked for in the app's window (as its administrator - Windows asked): choose a model
    /// (Model), remove one (Model), switch the assistant (IsOn). The server does it as the page would, through the same
    /// rules, and answers with a welcome - or refused.
    /// </summary>
    public sealed record MachineRequest(string Action, string? Model, bool? IsOn);

    public static class MachineActions
    {
        public const string Choose = "choose", Remove = "remove", Switch = "switch";
    }

    // ---- From the server -----------------------------------------------------------------------------------------------

    /// <summary>
    /// What the computer is to do, sent when it connects, when it told what it is (hello) and whenever an administrator
    /// changes it: the model to have ready (null: none), whether it is switched on, the SHA-256 of the app the server has
    /// (null: none - another than its own means it updates itself from AppPath), the suggested models, and the company's
    /// language (2026-12-06, "en", "tr": the app's own words follow it; an older server sends none, an older app reads none).
    /// </summary>
    public sealed record MachineWelcome(string? Model, bool IsOn, string? AppSha256, List<MachineSuggestion>? Suggested = null, string? Language = null);

    /// <summary>A model the server suggests, and whether it runs on this computer (by the memory it told) - for the app's window.</summary>
    public sealed record MachineSuggestion(string Name, double SizeGb, double MemoryGb, string Note, bool Fits);

    /// <summary>A question: the instructions, the question with its facts, how long the answer may be, how much the model reads.</summary>
    public sealed record MachineAsk(string AskId, string Instructions, string Question, int MaxTokens, int ContextTokens);

    public sealed record MachineCancel(string AskId);

    /// <summary>Delete a model from the computer's disk.</summary>
    public sealed record MachineRemove(string Model);

    /// <summary>The computer was removed: it forgets its key and stops.</summary>
    public sealed record MachineBye(string Reason);

    // ---- Pairing (HTTPS, once) -----------------------------------------------------------------------------------------

    /// <summary>The sealed part of the code, and the computer's name.</summary>
    public sealed record MachinePairRequest(string Code, string Name);

    /// <summary>The computer's Id and its key: given this once; and the company's language, as the welcome's.</summary>
    public sealed record MachinePairAnswer(Guid MachineId, string Key, string? Language = null);

    /// <summary>Why a request of the computer was refused (pairing, or a request from its window), in a sentence for the person at it.</summary>
    public sealed record MachineRefusal(string Problem);
}
