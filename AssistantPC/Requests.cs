using ArvordAI.Protocol;
using System.Text.Json;

namespace ArvordAI
{
    /// <summary>
    /// What the window asks the service for (choose a model, remove one, switch the assistant): a file each in Requests,
    /// a folder only administrators and the service may write in - so the window writes it through this program run as an
    /// administrator (--request; Windows asks), and a person who is not one cannot change the company's assistant. The
    /// service takes them in order and sends them to the server, which decides (MachineRequest).
    /// </summary>
    internal static class Requests
    {
        public const string Choose = "choose", Remove = "remove", On = "on", Off = "off";

        /// <summary>Writes one request; 0 when it is written. Its model's name holds only what model names hold.</summary>
        public static int Write(string action, string? model)
        {
            MachineRequest? request = action switch
            {
                Choose when IsName(model) => new MachineRequest(MachineActions.Choose, model, null),
                Remove when IsName(model) => new MachineRequest(MachineActions.Remove, model, null),
                On => new MachineRequest(MachineActions.Switch, null, true),
                Off => new MachineRequest(MachineActions.Switch, null, false),
                _ => null
            };
            if (request is null)
                return 2;
            try
            {
                Directory.CreateDirectory(Places.Requests);
                var file = Path.Combine(Places.Requests, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json");
                File.WriteAllText(file, JsonSerializer.Serialize(request, MachineProtocol.Json));
                return 0;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"A request was not written: {e.Message}");
                return 1;
            }
        }

        /// <summary>The requests waiting, oldest first; each is gone once taken.</summary>
        public static List<MachineRequest> Take()
        {
            var taken = new List<MachineRequest>();
            if (!Directory.Exists(Places.Requests))
                return taken;
            foreach (var file in Directory.GetFiles(Places.Requests, "*.json").Order(StringComparer.Ordinal))
            {
                try
                {
                    var request = JsonSerializer.Deserialize<MachineRequest>(File.ReadAllText(file), MachineProtocol.Json);
                    File.Delete(file);
                    if (request is not null)
                        taken.Add(request);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
                {
                    Log.Write($"A request was not read ({Path.GetFileName(file)}): {e.Message}");
                    TryDelete(file);
                }
            }
            return taken;
        }

        /// <summary>Whether a text can be a model's name (letters, digits and . _ - / :) - also what keeps a command line whole.</summary>
        public static bool IsName(string? model) =>
            !string.IsNullOrWhiteSpace(model) && model.Length <= 200 && model.All(c => char.IsAsciiLetterOrDigit(c) || "._-/:".Contains(c));

        private static void TryDelete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // read again next time, and refused again
            }
        }
    }

    /// <summary>Model names: "qwen3.5" is "qwen3.5:latest" (Ollama's own rule; the server's is AssistantMachineRules.SameModel).</summary>
    internal static class ModelNames
    {
        public static bool Same(string? a, string? b)
        {
            if (a is null || b is null)
                return false;
            static string Full(string name) => name.Contains(':') ? name : name + ":latest";
            return string.Equals(Full(a.Trim()), Full(b.Trim()), StringComparison.OrdinalIgnoreCase);
        }
    }
}
