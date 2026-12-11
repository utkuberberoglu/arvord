using App.Application.Features.Files;
using App.Domain.Options;
using App.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Short-lived links to files, signed with ASP.NET Core Data Protection (the server's own keys; no crypto of ours):
    /// api/Files/content/{token}, the token carrying the file's Id and when it expires (Files:LinkMinutes). An image tag
    /// cannot send who the viewer is, so the link itself is the right to read: it is given only by a screen that checked
    /// the viewer may see the file, and stops working soon. A person's picture has its own lasting link,
    /// api/Files/photo/{token} (another purpose: neither token opens the other's address).
    /// </summary>
    public sealed class FileLinks(IDataProtectionProvider protection, IOptions<FileOption> options) : IFileLinks
    {
        private const string Prefix = "/api/Files/content/";
        private const string PhotoPrefix = "/api/Files/photo/";
        private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("BPM.Files.Links").ToTimeLimitedDataProtector();
        private readonly IDataProtector photos = protection.CreateProtector("BPM.Files.Photos");

        public string UrlOf(Guid fileId) =>
            Prefix + protector.Protect(fileId.ToString("N"), TimeSpan.FromMinutes(Math.Max(1, options.Value.LinkMinutes)));

        public Guid? FileOf(string? link) => Read(protector, link);

        // A picture's link is lasting: made once per file and kept (performance review, 2026-10-29) - everyone's list is asked
        // for on every page, and the same link lets the browser keep the picture instead of fetching it again.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, string> photoLinks = new();

        public string PhotoUrlOf(Guid fileId) => photoLinks.GetOrAdd(fileId, id => PhotoPrefix + photos.Protect(id.ToString("N")));

        public Guid? PhotoOf(string? link) => Read(photos, link);

        private static Guid? Read(IDataProtector by, string? link)
        {
            if (string.IsNullOrWhiteSpace(link))
                return null;
            var token = link.Contains('/') ? link[(link.LastIndexOf('/') + 1)..] : link;
            try
            {
                return Guid.TryParseExact(by.Unprotect(token), "N", out var id) ? id : null;
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return null; // not ours, changed or expired
            }
        }
    }

    /// <summary>
    /// A FileRef in any answer (a page's values, a list, a command, a lookup) is written with its link and what the screen
    /// needs to show it without reading it: { id, name, url, isImage, size } (IFileFacts, from its Files row; a file that
    /// is not there goes without them). Whatever screen sends it has already decided the viewer may see it; this only signs
    /// that.
    /// </summary>
    public sealed class FileRefJsonConverter(IFileLinks links, IFileFacts facts) : JsonConverter<FileRef>
    {
        public override FileRef? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            string? Text(string name) => root.EnumerateObject().FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { Value.ValueKind: JsonValueKind.String } p ? p.Value.GetString() : null;
            return Guid.TryParse(Text("id"), out var id) ? new FileRef(id, Text("name") ?? string.Empty) : null;
        }

        public override void Write(Utf8JsonWriter writer, FileRef value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("id", value.Id);
            writer.WriteString("name", value.Name);
            writer.WriteString("url", links.UrlOf(value.Id));
            if (facts.Of(value.Id) is { } fact)
            {
                writer.WriteBoolean("isImage", fact.IsImage);
                writer.WriteNumber("size", fact.Size);
            }
            writer.WriteEndObject();
        }
    }
}
