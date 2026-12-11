using App.Application.Texts;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace App.Application.Features.Assistant
{
    // ---- What a computer is now: told by its app, kept in the server's memory (AssistantLink), never stored ------------

    public sealed record LiveGpu(string Name, double? MemoryGb);

    public sealed record LiveModel(string Name, double SizeGb);

    public sealed record LivePull(string Model, long Completed, long Total);

    /// <summary>
    /// A computer as it is now. Connected false: only LastSeen (when its connection closed, since this server started) is
    /// known. Ready: the model loaded and answering; Pull: a download on its way; Problem: what went wrong (null: nothing).
    /// TokensPerSecond: how fast it last wrote an answer, MeasuredAt when.
    /// </summary>
    public sealed record MachineLive(
        bool Connected, DateTime? LastSeen, string? App, string? Ollama, double? MemoryGb, IReadOnlyList<LiveGpu> Gpus,
        double? DiskFreeGb, IReadOnlyList<LiveModel> Models, string? Ready, LivePull? Pull, double? TokensPerSecond,
        DateTime? MeasuredAt, string? Problem)
    {
        public static MachineLive Away(DateTime? lastSeen) => new(false, lastSeen, null, null, null, [], null, [], null, null, null, null, null);
    }

    /// <summary>
    /// The live connections of the assistant's computers (user decision 2026-11-07). Infrastructure: WebApp.API
    /// (Extensions/AssistantLink - the WebSocket each computer opens; it is also the IAssistantModel that asks them).
    /// </summary>
    public interface IAssistantLink
    {
        MachineLive StateOf(Guid machineId);

        /// <summary>Tells a connected computer what its row says now (model, switch); one not connected reads it when it connects.</summary>
        Task ChangedAsync(Guid machineId);

        /// <summary>Asks a connected computer to delete a model from its disk.</summary>
        void RemoveModel(Guid machineId, string model);

        /// <summary>The computer was removed: it is told so (it forgets its key) and its connection closes.</summary>
        void Forget(Guid machineId);

        /// <summary>A short question, to see how fast the computer answers: its speed, or why it could not.</summary>
        Task<(double? TokensPerSecond, string? Problem)> TestAsync(Guid machineId, CancellationToken cancellation);

        /// <summary>The app's download address when the server has its file (AssistantPC/ built into the frontend's downloads); null: none.</summary>
        string? AppUrl { get; }
    }

    /// <summary>
    /// The pairing code (user decision 2026-11-07): the server's address and the new computer's Id, sealed by the server's
    /// own keys and good for Assistant:PairingMinutes. Nothing is stored for it; the Id makes it work once (the row takes it).
    /// Infrastructure: WebApp.API (Data Protection; the code's form is the protocol's, MachineProtocol).
    /// </summary>
    public interface IAssistantCodes
    {
        /// <summary>The whole line an administrator pastes into the app.</summary>
        string CodeOf(string address, Guid machineId, TimeSpan life);

        /// <summary>The computer's Id; null when the part is not ours, was changed or has expired.</summary>
        Guid? MachineOf(string? sealedPart);
    }

    /// <summary>A suggested model: its Ollama name, about how much it downloads, how much memory it needs to answer, what it is like.</summary>
    public sealed record SuggestedModel(string Name, double SizeGb, double MemoryGb, string Note);

    /// <summary>The rules of the assistant's computers, in one place.</summary>
    public static partial class AssistantMachineRules
    {
        public const int NameLength = 100;
        public const int ModelLength = 200;

        /// <summary>
        /// The models offered first, small to large (from the Ollama library, 2026-11-07; Qwen3.5, Apache 2.0). They change
        /// with a product version; any other model of the library can be chosen by its name. The memory is the model with its
        /// context and the program around it (the graphics card's memory counts too).
        /// </summary>
        public static IReadOnlyList<SuggestedModel> Suggested =>
        [
            new("qwen3.5:4b", 3.4, 6, Text.Of("assistant.modelFaster")),
            new("qwen3.5:9b", 6.6, 10, Text.Of("assistant.modelBalanced")),
            new("qwen3.5:27b", 17, 22, Text.Of("assistant.modelBetter")),
        ];

        /// <summary>A new key: 32 random bytes, as URL-safe text.</summary>
        public static string NewKey() =>
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>What is kept of a key: its SHA-256, in hex.</summary>
        public static string HashOf(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

        /// <summary>Whether the key is the one whose hash is kept (in constant time).</summary>
        public static bool Matches(string keyHash, string key) =>
            CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(keyHash), Encoding.ASCII.GetBytes(HashOf(key)));

        /// <summary>The computer's name as it is kept: trimmed, at most NameLength, never empty.</summary>
        public static string NameOf(string? name)
        {
            var text = (name ?? string.Empty).Trim();
            return text.Length == 0 ? App.Application.Texts.Text.Of("assistant.defaultComputerName") : text.Length > NameLength ? text[..NameLength] : text;
        }

        /// <summary>Why a model's name cannot be used (null: it can): an Ollama name - library, user/name or a hf.co path, with a tag.</summary>
        public static string? ModelProblem(string? model) =>
            string.IsNullOrWhiteSpace(model) ? Text.Of("assistant.chooseModel")
                : model.Length > ModelLength ? Text.Of("assistant.modelNameTooLong", new { length = ModelLength })
                : OllamaName().IsMatch(model) ? null
                : Text.Of("assistant.notModelName");

        /// <summary>
        /// Whether two names are one model: "gemma3" is "gemma3:latest", in any case (Ollama's own rule; the app's
        /// ModelNames.Same and the page's sameModel say the same).
        /// </summary>
        public static bool SameModel(string? a, string? b)
        {
            if (a is null || b is null)
                return false;
            static string Full(string name) => name.Contains(':') ? name : name + ":latest";
            return string.Equals(Full(a.Trim()), Full(b.Trim()), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether a model needing this much memory runs on a computer with this much memory and graphics memory.</summary>
        public static bool Fits(double need, double? memoryGb, double? graphicsGb) =>
            memoryGb is not double memory || memory + (graphicsGb ?? 0) >= need;

        [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._\-/:]*$")]
        private static partial Regex OllamaName();
    }
}
