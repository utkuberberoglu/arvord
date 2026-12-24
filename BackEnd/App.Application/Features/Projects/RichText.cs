using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The work tracker's rich text (2026-11-06, the work tracking plan's P2): a ticket's description and its comments are a document
    /// of our own - JSON, { "v": 1, "blocks": [...] } - never HTML, so nothing in it ever runs. The one class that reads,
    /// checks and writes it: every text is checked against the list of what a document may hold and written back in one form
    /// (equal content, equal text) - and a text of plain paragraphs is kept as plain text, as every text was before (an older
    /// phone app still reads it). A stored text that is not a document (one written before, a phone's plain edit) is read as
    /// plain text: paragraphs apart by an empty line, its mentions (&lt;@Id&gt;) kept - no migration.
    ///
    /// Blocks: paragraph { content }, heading { level 1-3, content }, list { style bullet|number|check, items [{ checked?,
    /// blocks }] }, quote { blocks }, code { lang?, text }, panel { tone info|note|success|warning|error, blocks }, rule,
    /// table { header, rows [[{ blocks }]] }, image { file }. Inline content: { text, marks? [b, i, s, u, code], link? } -
    /// a link is http, https or mailto - { mention: personId }, { br: true }.
    /// </summary>
    public static partial class RichText
    {
        public const int MaxLength = 256 * 1024;
        private const int MaxDepth = 6;
        private const int MaxRows = 50;
        private const int MaxColumns = 20;
        private static readonly HashSet<string> Marks = ["b", "i", "s", "u", "code"];
        private static readonly HashSet<string> Tones = ["info", "note", "success", "warning", "error"];
        private static readonly HashSet<string> ListStyles = ["bullet", "number", "check"];

        /// <summary>The text as it is stored: a document checked and written in its one form (null when empty), or why not.</summary>
        public static (string? Stored, string? Problem) Normalize(string? asked, IReadOnlySet<Guid>? files = null)
        {
            if (string.IsNullOrWhiteSpace(asked))
                return (null, null);
            if (asked.Length > MaxLength)
                return (null, App.Application.Texts.Text.Of("tickets.textTooLong"));
            JsonObject document;
            if (IsDocument(asked))
            {
                var problem = Check(asked, files, out document);
                if (problem is not null)
                    return (null, problem);
            }
            else
                document = FromPlainText(asked);
            if (IsEmpty(document))
                return (null, null);
            // The one form: a text of plain paragraphs (words, line breaks, mentions) is kept as that plain text - as every
            // text was kept before, so what reads plain text (an older phone app) still reads it; anything more is the document.
            var stored = document.ToJsonString();
            return PlainFormOf(document) is { } plain && FromPlainText(plain).ToJsonString() == stored ? (plain, null) : (stored, null);
        }

        /// <summary>Whether a stored text is a document (else plain text: a phone edits it as it is).</summary>
        public static bool IsDocument(string? stored) => stored is not null && stored.TrimStart().StartsWith("{\"v\"", StringComparison.Ordinal);

        // The plain text a document of plain paragraphs is: paragraphs apart by an empty line, a line break as a new line,
        // a mention as <@Id>; null when it holds more than that.
        private static string? PlainFormOf(JsonObject document)
        {
            var paragraphs = new List<string>();
            foreach (var block in (document["blocks"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (Type(block) != "paragraph")
                    return null;
                var line = new StringBuilder();
                foreach (var inline in (block["content"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (Text(inline["mention"]) is string mention)
                        line.Append("<@").Append(mention).Append('>');
                    else if (inline.ContainsKey("br"))
                        line.Append('\n');
                    else if (inline.ContainsKey("marks") || inline.ContainsKey("link"))
                        return null;
                    else
                        line.Append(Text(inline["text"]));
                }
                paragraphs.Add(line.ToString());
            }
            var plain = string.Join("\n\n", paragraphs);
            return IsDocument(plain) ? null : plain;
        }

        /// <summary>A stored text without the images it shows that are not among files (a ticket's copy has none of its files).</summary>
        public static string? KeepImages(string? stored, IReadOnlySet<Guid> files)
        {
            if (stored is null || !IsDocument(stored))
                return stored;
            var document = Read(stored);
            void Prune(JsonNode? list)
            {
                if (list is not JsonArray blocks)
                    return;
                for (var i = blocks.Count - 1; i >= 0; i--)
                {
                    if (blocks[i] is not JsonObject block)
                        continue;
                    if (Type(block) == "image" && !(Guid.TryParse(Text(block["file"]), out var file) && files.Contains(file)))
                        blocks.RemoveAt(i);
                    else
                        foreach (var inner in Children(block))
                            Prune(inner);
                }
            }
            Prune(document["blocks"]);
            return Normalize(document.ToJsonString(), files).Stored;
        }

        /// <summary>The people a text mentions (a document's mentions, or a plain text's &lt;@Id&gt;).</summary>
        public static IReadOnlyList<Guid> MentionsOf(string? stored) =>
            stored is null ? [] : Inlines(Read(stored)).Select(i => i["mention"]?.GetValue<string>()).Where(m => m is not null)
                .Select(m => Guid.TryParse(m, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();

        /// <summary>The files a text shows (its images).</summary>
        public static IReadOnlyList<Guid> FilesOf(string? stored) =>
            stored is null ? [] : Blocks(Read(stored)).Where(b => Type(b) == "image")
                .Select(b => Guid.TryParse(b["file"]?.GetValue<string>(), out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();

        /// <summary>The text as people read it, without its look: words, a mention as "@Name", a line per block (search, notifications).</summary>
        public static string PlainOf(string? stored, IReadOnlyDictionary<Guid, string> names)
        {
            if (stored is null)
                return string.Empty;
            var plain = new StringBuilder();
            Write(Read(stored)["blocks"] as JsonArray, plain, names);
            return plain.ToString().Trim();
        }

        // ---- Reading ---------------------------------------------------------------------------------------------

        // A stored text as a document: itself, or its plain text made one (a stored text was checked when it was written).
        private static JsonObject Read(string stored)
        {
            if (IsDocument(stored))
                try
                {
                    if (JsonNode.Parse(stored) is JsonObject document)
                        return document;
                }
                catch (JsonException)
                {
                    // not ours after all: read as plain text
                }
            return FromPlainText(stored);
        }

        /// <summary>A plain text as a document: a paragraph per run of lines (an empty line between), a line break inside, &lt;@Id&gt; as a mention.</summary>
        public static JsonObject FromPlainText(string text)
        {
            var blocks = new JsonArray();
            foreach (var part in BlankLine().Split(text.Replace("\r\n", "\n").Trim()))
            {
                if (part.Trim().Length == 0)
                    continue;
                var content = new JsonArray();
                var lines = part.Split('\n');
                for (var i = 0; i < lines.Length; i++)
                {
                    if (i > 0)
                        content.Add(new JsonObject { ["br"] = true });
                    var at = 0;
                    foreach (Match mention in Mention().Matches(lines[i]))
                    {
                        if (mention.Index > at)
                            content.Add(new JsonObject { ["text"] = lines[i][at..mention.Index] });
                        content.Add(new JsonObject { ["mention"] = mention.Groups[1].Value.ToLowerInvariant() });
                        at = mention.Index + mention.Length;
                    }
                    if (at < lines[i].Length)
                        content.Add(new JsonObject { ["text"] = lines[i][at..] });
                }
                blocks.Add(new JsonObject { ["type"] = "paragraph", ["content"] = content });
            }
            return new JsonObject { ["v"] = 1, ["blocks"] = blocks };
        }

        // ---- Checking (and writing in the one form) -------------------------------------------------------------

        private static string? Check(string asked, IReadOnlySet<Guid>? files, out JsonObject document)
        {
            document = new JsonObject { ["v"] = 1, ["blocks"] = new JsonArray() };
            JsonNode? parsed;
            try
            {
                parsed = JsonNode.Parse(asked);
            }
            catch (JsonException)
            {
                return App.Application.Texts.Text.Of("tickets.textUnreadable");
            }
            if (parsed is not JsonObject root || Number(root["v"]) != 1)
                return App.Application.Texts.Text.Of("tickets.textUnreadable");
            if (Unknown(root, "v", "blocks") is { } extra)
                return extra;
            var (blocks, problem) = CheckBlocks(root["blocks"], files, 1);
            if (problem is not null)
                return problem;
            document["blocks"] = blocks;
            return null;
        }

        private static (JsonArray Blocks, string? Problem) CheckBlocks(JsonNode? node, IReadOnlySet<Guid>? files, int depth)
        {
            var blocks = new JsonArray();
            if (depth > MaxDepth)
                return (blocks, App.Application.Texts.Text.Of("tickets.textTooDeep"));
            if (node is not JsonArray asked)
                return (blocks, App.Application.Texts.Text.Of("tickets.textUnreadable"));
            foreach (var item in asked)
            {
                if (item is not JsonObject block)
                    return (blocks, App.Application.Texts.Text.Of("tickets.textUnreadable"));
                var (checkedBlock, problem) = CheckBlock(block, files, depth);
                if (problem is not null)
                    return (blocks, problem);
                if (checkedBlock is not null)
                    blocks.Add(checkedBlock);
            }
            return (blocks, null);
        }

        private static (JsonObject? Block, string? Problem) CheckBlock(JsonObject block, IReadOnlySet<Guid>? files, int depth)
        {
            switch (Type(block))
            {
                case "paragraph":
                {
                    if (Unknown(block, "type", "content") is { } extra) return (null, extra);
                    var (content, problem) = CheckInlines(block["content"]);
                    return (problem is null ? new JsonObject { ["type"] = "paragraph", ["content"] = content } : null, problem);
                }
                case "heading":
                {
                    if (Unknown(block, "type", "level", "content") is { } extra) return (null, extra);
                    var level = Number(block["level"]);
                    if (level is not (1 or 2 or 3)) return (null, App.Application.Texts.Text.Of("tickets.headingLevel"));
                    var (content, problem) = CheckInlines(block["content"]);
                    return (problem is null ? new JsonObject { ["type"] = "heading", ["level"] = level, ["content"] = content } : null, problem);
                }
                case "list":
                {
                    if (Unknown(block, "type", "style", "items") is { } extra) return (null, extra);
                    var style = Text(block["style"]);
                    if (style is null || !ListStyles.Contains(style)) return (null, App.Application.Texts.Text.Of("tickets.listStyle"));
                    if (block["items"] is not JsonArray items || items.Count == 0) return (null, App.Application.Texts.Text.Of("tickets.listHasItems"));
                    var outItems = new JsonArray();
                    foreach (var entry in items)
                    {
                        if (entry is not JsonObject listItem || Unknown(listItem, "checked", "blocks") is not null) return (null, App.Application.Texts.Text.Of("tickets.listItemUnreadable"));
                        var (inner, problem) = CheckBlocks(listItem["blocks"], files, depth + 1);
                        if (problem is not null) return (null, problem);
                        var outItem = new JsonObject();
                        if (style == "check") outItem["checked"] = listItem["checked"]?.GetValueKind() == JsonValueKind.True;
                        outItem["blocks"] = inner;
                        outItems.Add(outItem);
                    }
                    return (new JsonObject { ["type"] = "list", ["style"] = style, ["items"] = outItems }, null);
                }
                case "quote":
                {
                    if (Unknown(block, "type", "blocks") is { } extra) return (null, extra);
                    var (inner, problem) = CheckBlocks(block["blocks"], files, depth + 1);
                    return (problem is null ? new JsonObject { ["type"] = "quote", ["blocks"] = inner } : null, problem);
                }
                case "panel":
                {
                    if (Unknown(block, "type", "tone", "blocks") is { } extra) return (null, extra);
                    var tone = Text(block["tone"]);
                    if (tone is null || !Tones.Contains(tone)) return (null, App.Application.Texts.Text.Of("tickets.panelTone"));
                    var (inner, problem) = CheckBlocks(block["blocks"], files, depth + 1);
                    return (problem is null ? new JsonObject { ["type"] = "panel", ["tone"] = tone, ["blocks"] = inner } : null, problem);
                }
                case "code":
                {
                    if (Unknown(block, "type", "lang", "text") is { } extra) return (null, extra);
                    var lang = Text(block["lang"])?.Trim();
                    if (lang is { Length: > 30 } || (lang is not null && !LanguageName().IsMatch(lang))) return (null, App.Application.Texts.Text.Of("tickets.codeLanguage"));
                    var code = new JsonObject { ["type"] = "code" };
                    if (!string.IsNullOrEmpty(lang)) code["lang"] = lang.ToLowerInvariant();
                    code["text"] = Text(block["text"]) ?? string.Empty;
                    return (code, null);
                }
                case "rule":
                    return Unknown(block, "type") is { } ruleExtra ? (null, ruleExtra) : (new JsonObject { ["type"] = "rule" }, null);
                case "table":
                {
                    if (Unknown(block, "type", "header", "rows") is { } extra) return (null, extra);
                    if (block["rows"] is not JsonArray rows || rows.Count == 0) return (null, App.Application.Texts.Text.Of("tickets.tableHasRows"));
                    if (rows.Count > MaxRows) return (null, App.Application.Texts.Text.Of("tickets.tableRows", new { max = MaxRows }));
                    var outRows = new JsonArray();
                    foreach (var rowNode in rows)
                    {
                        if (rowNode is not JsonArray row || row.Count == 0) return (null, App.Application.Texts.Text.Of("tickets.tableRowUnreadable"));
                        if (row.Count > MaxColumns) return (null, App.Application.Texts.Text.Of("tickets.tableColumns", new { max = MaxColumns }));
                        var outRow = new JsonArray();
                        foreach (var cellNode in row)
                        {
                            if (cellNode is not JsonObject cell || Unknown(cell, "blocks") is not null) return (null, App.Application.Texts.Text.Of("tickets.tableCellUnreadable"));
                            var (inner, problem) = CheckBlocks(cell["blocks"], files, depth + 1);
                            if (problem is not null) return (null, problem);
                            outRow.Add(new JsonObject { ["blocks"] = inner });
                        }
                        outRows.Add(outRow);
                    }
                    return (new JsonObject { ["type"] = "table", ["header"] = block["header"]?.GetValueKind() == JsonValueKind.True, ["rows"] = outRows }, null);
                }
                case "image":
                {
                    if (Unknown(block, "type", "file") is { } extra) return (null, extra);
                    if (!Guid.TryParse(Text(block["file"]), out var file)) return (null, App.Application.Texts.Text.Of("tickets.imageIsFile"));
                    if (files is null || !files.Contains(file)) return (null, App.Application.Texts.Text.Of("tickets.imageAttached"));
                    return (new JsonObject { ["type"] = "image", ["file"] = file.ToString() }, null);
                }
                default:
                    return (null, App.Application.Texts.Text.Of("tickets.textHoldsSomething"));
            }
        }

        private static (JsonArray Content, string? Problem) CheckInlines(JsonNode? node)
        {
            var content = new JsonArray();
            if (node is null)
                return (content, null);
            if (node is not JsonArray asked)
                return (content, App.Application.Texts.Text.Of("tickets.textUnreadable"));
            foreach (var item in asked)
            {
                if (item is not JsonObject inline)
                    return (content, App.Application.Texts.Text.Of("tickets.textUnreadable"));
                if (inline.ContainsKey("mention"))
                {
                    if (Unknown(inline, "mention") is { } extra || !Guid.TryParse(Text(inline["mention"]), out var person))
                        return (content, App.Application.Texts.Text.Of("tickets.mentionUnreadable"));
                    content.Add(new JsonObject { ["mention"] = person.ToString() });
                }
                else if (inline.ContainsKey("br"))
                {
                    if (Unknown(inline, "br") is not null) return (content, App.Application.Texts.Text.Of("tickets.textUnreadable"));
                    content.Add(new JsonObject { ["br"] = true });
                }
                else
                {
                    if (Unknown(inline, "text", "marks", "link") is { } extra) return (content, extra);
                    var text = Text(inline["text"])?.Replace("\r\n", "\n").Replace('\r', '\n');
                    if (string.IsNullOrEmpty(text))
                        continue; // an empty run is nothing
                    var marks = new List<string>();
                    if (inline["marks"] is JsonArray asks)
                        foreach (var mark in asks)
                        {
                            var name = Text(mark);
                            if (name is null || !Marks.Contains(name)) return (content, App.Application.Texts.Text.Of("tickets.textStyle"));
                            if (!marks.Contains(name)) marks.Add(name);
                        }
                    else if (inline["marks"] is not null)
                        return (content, App.Application.Texts.Text.Of("tickets.textUnreadable"));
                    var link = Text(inline["link"])?.Trim();
                    if (link is not null && !SafeLink(link))
                        return (content, App.Application.Texts.Text.Of("tickets.linkKind"));
                    // The one form: a new line inside a run is a line break; a run next to an equal one (the same marks and link) is one run.
                    var pieces = text.Split('\n');
                    for (var i = 0; i < pieces.Length; i++)
                    {
                        if (i > 0)
                            content.Add(new JsonObject { ["br"] = true });
                        if (pieces[i].Length == 0)
                            continue;
                        var run = new JsonObject { ["text"] = pieces[i] };
                        if (marks.Count > 0) run["marks"] = new JsonArray(marks.Order(StringComparer.Ordinal).Select(m => (JsonNode)m!).ToArray());
                        if (link is not null) run["link"] = link;
                        if (content.Count > 0 && content[^1] is JsonObject before && before.ContainsKey("text") && SameLook(before, run))
                            before["text"] = Text(before["text"]) + pieces[i];
                        else
                            content.Add(run);
                    }
                }
            }
            return (content, null);
        }

        private static bool SafeLink(string link) =>
            Uri.TryCreate(link, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);

        private static bool SameLook(JsonObject a, JsonObject b) =>
            (a["marks"]?.ToJsonString() ?? "") == (b["marks"]?.ToJsonString() ?? "") && Text(a["link"]) == Text(b["link"]);

        private static string? Unknown(JsonObject node, params string[] known) =>
            node.Select(p => p.Key).FirstOrDefault(k => !known.Contains(k)) is string other ? App.Application.Texts.Text.Of("tickets.textHoldsOther", new { other }) : null;

        private static bool IsEmpty(JsonObject document) =>
            document["blocks"] is not JsonArray blocks || blocks.All(b => b is JsonObject o && Type(o) == "paragraph" && (o["content"] as JsonArray)?.Count is null or 0);

        // ---- Walking ---------------------------------------------------------------------------------------------

        private static string? Type(JsonObject block) => Text(block["type"]);

        private static string? Text(JsonNode? node) => node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;

        // A whole number (1.5 or a number too big is no number here: refused, not an error).
        private static int? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

        private static IEnumerable<JsonObject> Blocks(JsonObject document)
        {
            IEnumerable<JsonObject> Walk(JsonNode? list)
            {
                foreach (var block in (list as JsonArray ?? []).OfType<JsonObject>())
                {
                    yield return block;
                    foreach (var inner in Children(block).SelectMany(Walk))
                        yield return inner;
                }
            }
            return Walk(document["blocks"]);
        }

        // The block lists inside a block: a quote's, a panel's, each list item's, each table cell's.
        private static IEnumerable<JsonNode?> Children(JsonObject block) => Type(block) switch
        {
            "quote" or "panel" => [block["blocks"]],
            "list" => (block["items"] as JsonArray ?? []).OfType<JsonObject>().Select(i => i["blocks"]),
            "table" => (block["rows"] as JsonArray ?? []).OfType<JsonArray>().SelectMany(r => r.OfType<JsonObject>()).Select(c => c["blocks"]),
            _ => []
        };

        private static IEnumerable<JsonObject> Inlines(JsonObject document) =>
            Blocks(document).SelectMany(b => (b["content"] as JsonArray ?? []).OfType<JsonObject>());

        private static void Write(JsonArray? blocks, StringBuilder plain, IReadOnlyDictionary<Guid, string> names)
        {
            foreach (var block in (blocks ?? []).OfType<JsonObject>())
            {
                switch (Type(block))
                {
                    case "code":
                        plain.Append(Text(block["text"])).Append('\n');
                        break;
                    case "image" or "rule":
                        break;
                    default:
                        foreach (var inline in (block["content"] as JsonArray ?? []).OfType<JsonObject>())
                        {
                            if (Text(inline["mention"]) is string mention)
                                plain.Append(Guid.TryParse(mention, out var id) && names.TryGetValue(id, out var name) ? $"@{name}" : "@Unknown");
                            else if (inline.ContainsKey("br"))
                                plain.Append('\n');
                            else
                                plain.Append(Text(inline["text"]));
                        }
                        if (block["content"] is not null)
                            plain.Append('\n');
                        foreach (var inner in Children(block))
                            Write(inner as JsonArray, plain, names);
                        break;
                }
            }
        }

        [GeneratedRegex(@"\n[ \t]*\n")]
        private static partial Regex BlankLine();

        [GeneratedRegex(@"<@([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>")]
        private static partial Regex Mention();

        [GeneratedRegex(@"^[a-zA-Z0-9#+.\-]*$")]
        private static partial Regex LanguageName();
    }
}
