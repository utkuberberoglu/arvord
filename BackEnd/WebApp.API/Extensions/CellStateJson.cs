using App.Sdk;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A state in a list cell (SDK 1.17, CellState) in any answer - a command's rows, a list page's - is written
    /// { "text": "Waiting for approval", "tone": "waiting", "detail": "Approval · waits for Priya Nair" }: the tone by its
    /// name in lower case (draft, waiting, open, part, done, stopped, problem, warning), detail null when there is none.
    /// The page draws it and colours it by its tone in CSS; nothing else is read from it.
    /// </summary>
    public sealed class CellStateJsonConverter : JsonConverter<CellState>
    {
        public override CellState? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;
            string? Text(string name) => root.EnumerateObject().FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { Value.ValueKind: JsonValueKind.String } p ? p.Value.GetString() : null;
            return Enum.TryParse<StateTone>(Text("tone"), ignoreCase: true, out var tone) && Enum.IsDefined(tone)
                ? new CellState(Text("text") ?? string.Empty, tone, Text("detail"))
                : null;
        }

        public override void Write(Utf8JsonWriter writer, CellState value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("text", value.Text);
            writer.WriteString("tone", value.Tone.ToString().ToLowerInvariant());
            if (value.Detail is null)
                writer.WriteNull("detail");
            else
                writer.WriteString("detail", value.Detail);
            writer.WriteEndObject();
        }
    }
}
