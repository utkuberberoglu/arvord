using ArvordAI.Protocol;
using System.Text.Json;

namespace ArvordAI
{
    /// <summary>
    /// What the agent is doing, for the window (status.json, written by the service and read by the window as a person) -
    /// the window and the service share nothing else. The server gets the same as MachineStatus.
    /// </summary>
    internal sealed record AgentState
    {
        public string? Server { get; init; }
        public bool Connected { get; init; }
        /// <summary>Why it is not connected (null: it is, or it is trying for the first time).</summary>
        public string? LinkProblem { get; init; }
        /// <summary>Ollama's version while it runs.</summary>
        public string? Ollama { get; init; }
        /// <summary>A download on its way: the model program or a model.</summary>
        public MachinePull? Pull { get; init; }
        /// <summary>The model an administrator chose.</summary>
        public string? Model { get; init; }
        public bool IsOn { get; init; } = true;
        /// <summary>The model loaded and answering.</summary>
        public string? Ready { get; init; }
        public string? Problem { get; init; }
        /// <summary>The computer was removed in Administration → Assistant (or never connected).</summary>
        public bool Removed { get; init; }
        /// <summary>The models the server suggests, and whether each fits this computer.</summary>
        public List<MachineSuggestion>? Suggested { get; init; }
        /// <summary>The models on this computer's disk.</summary>
        public List<MachineModel>? Models { get; init; }
        /// <summary>What the server said to the window's last request, when it refused it (or why it was not sent).</summary>
        public string? Notice { get; init; }
        public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
    }

    internal static class StatusFile
    {
        public static void Write(AgentState state)
        {
            try
            {
                Directory.CreateDirectory(Places.Data);
                var temporary = Places.Status + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(state with { UpdatedAt = DateTime.UtcNow }, MachineProtocol.Json));
                File.Move(temporary, Places.Status, overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"The state for the window was not written: {e.Message}");
            }
        }

        public static AgentState? Read()
        {
            try
            {
                if (!File.Exists(Places.Status))
                    return null;
                using var stream = new FileStream(Places.Status, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return JsonSerializer.Deserialize<AgentState>(stream, MachineProtocol.Json);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }
    }
}
