using App.Application.Texts;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace App.Application.Features.Pages
{
    /// <summary>
    /// The small tie file of a page folder (App.Processes/&lt;Process&gt;/Pages/&lt;Name&gt;/page.config.json):
    /// which process, and which step (null: the process's default page). The page itself is plain
    /// files next to it: page.html (the layout), page.css and page.js (optional).
    /// </summary>
    public sealed class PageConfig
    {
        public const int CurrentVersion = 1;

        public int SchemaVersion { get; set; } = CurrentVersion;
        public Guid Process { get; set; }
        public Guid? Step { get; set; }

        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = true
        };

        /// <summary>Null when it is not a page config: a broken file never breaks a screen.</summary>
        public static PageConfig? Parse(string json)
        {
            try
            {
                var config = JsonSerializer.Deserialize<PageConfig>(json, Json);
                return config is null || config.Process == Guid.Empty ? null : config;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public string ToJson() => JsonSerializer.Serialize(this, Json) + Environment.NewLine;
    }

    /// <summary>
    /// One page folder as read from disk. Process/Name are the folder names (used in the URLs of
    /// page.css / page.js: /processes/pages/&lt;Process&gt;/&lt;Name&gt;/page.css). Html is page.html's text
    /// (null: the folder has no page.html yet; the automatic page is used).
    /// </summary>
    /// <summary>A page's parts as the browser gets them, from a page folder or a design version (StyleUrl/ScriptUrl null: none).</summary>
    public sealed record PageParts(string? Html, string? StyleUrl, string? ScriptUrl);

    public sealed record PageSource(string Folder, string Process, string Name, PageConfig Config, string? Html, bool HasStyle, bool HasScript)
    {
        public string? StyleUrl => HasStyle ? $"/processes/pages/{Process}/{Name}/page.css" : null;
        public string? ScriptUrl => HasScript ? $"/processes/pages/{Process}/{Name}/page.js" : null;
    }

    /// <summary>
    /// Where page folders live. Infrastructure (file IO), so the implementation is in WebApp.API: on a
    /// development machine it reads the source folder (a saved file shows at once), elsewhere the files
    /// deployed with the build.
    /// </summary>
    public interface IPageStore
    {
        /// <summary>The page for this step: its own page if it has one, otherwise the process's default page, otherwise null.</summary>
        PageSource? Find(Guid templateId, Guid? stepId);

        /// <summary>Exactly this page (step null: the default page), or null when it has none.</summary>
        PageSource? Exact(Guid templateId, Guid? stepId);

        /// <summary>A file of the page's folder (page.css, page.js) as text, or null when it has none.</summary>
        string? ReadText(PageSource page, string file);
    }

    /// <summary>
    /// The page's HTML on its way to the browser - the one place that reads it. Only the
    /// &lt;bpm-field name="Code"&gt; tags are touched (a small reader, no HTML library - README decision 7):
    /// a field this step does not show is removed (its data never leaves the server), the others get
    /// their GUID (field="…", the tie; the name stays for people and page.js), and a shown field the
    /// HTML does not place yet is added at the end (a field added later is never lost). Everything else
    /// in the HTML is the page author's and passes through unchanged.
    /// </summary>
    public static partial class PageHtml
    {
        /// <summary>
        /// The HTML for these fields (code -> field id) on this step; Unknown lists names that match no
        /// field. A piece with data-bpm-hide="&lt;step id&gt;,…" naming this step is marked
        /// data-bpm-hidden; the list itself is not sent. The page view leaves the marked pieces out,
        /// then the rows and sections with nothing left in them.
        /// </summary>
        public static (string Html, List<string> Unknown) ForStep(string? html, IReadOnlyDictionary<string, Guid> codes, IReadOnlySet<Guid> shown, IReadOnlyList<(Guid Id, string Code)> order, Guid? stepId = null)
        {
            var unknown = new List<string>();
            var placed = new HashSet<Guid>();
            var source = HideAttribute().Replace(html ?? string.Empty, match =>
                stepId is Guid step && match.Groups["steps"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Any(s => Guid.TryParse(s, out var id) && id == step)
                    ? " hidden data-bpm-hidden"
                    : string.Empty);
            var result = FieldTag().Replace(source, match =>
            {
                var attributes = match.Groups["attrs"].Value;
                var name = Attribute(attributes, "name");
                if (name is null || !codes.TryGetValue(name, out var id))
                {
                    unknown.Add(name ?? Text.Of("pages.noName"));
                    return string.Empty;
                }
                if (!shown.Contains(id) || !placed.Add(id))
                    return string.Empty;
                var rest = FieldAttribute().Replace(attributes, string.Empty);
                return $"<bpm-field field=\"{id}\"{rest}></bpm-field>";
            });

            var missing = order.Where(f => shown.Contains(f.Id) && !placed.Contains(f.Id)).ToList();
            if (missing.Count > 0)
                result += Environment.NewLine + Section(null, 1, missing.Select(f => $"<bpm-field field=\"{f.Id}\" name=\"{f.Code}\"></bpm-field>"));
            return (result, unknown);
        }

        /// <summary>The page when there is no page.html yet: one section, the fields in order.</summary>
        public static string Automatic(IEnumerable<string> codes) =>
            Section(null, 1, codes.Select(code => $"<bpm-field name=\"{code}\"></bpm-field>"));

        /// <summary>A section in the page's standard structure (what the designer reads and writes).</summary>
        public static string Section(string? title, int columns, IEnumerable<string> items)
        {
            var html = new StringBuilder();
            html.Append($"<section class=\"bpm-section\" data-bpm-section data-columns=\"{columns}\">\n");
            if (!string.IsNullOrWhiteSpace(title))
                html.Append($"  <h3 class=\"bpm-section-title\">{WebUtility.HtmlEncode(title)}</h3>\n");
            html.Append("  <div class=\"bpm-grid\">\n");
            foreach (var item in items)
                html.Append($"    {item}\n");
            html.Append("  </div>\n</section>\n");
            return html.ToString();
        }

        /// <summary>The field names a page's HTML uses (the designer checks them before saving).</summary>
        public static IEnumerable<string> Names(string html) =>
            FieldTag().Matches(html).Select(m => Attribute(m.Groups["attrs"].Value, "name") ?? Text.Of("pages.noName"));

        /// <summary>
        /// The page without a deleted field's elements (&lt;bpm-field name="Code"&gt;, the name compared without case, as a page
        /// names fields) - a line holding nothing else goes whole - and the style ids (data-bpm-id) they had, whose rules go from
        /// page.css (PageCss.WithoutRules). Nothing else changes: a section left empty stays, as when the designer takes a
        /// field off a page (the page view leaves an empty section out). A new field of the same code is then placed by nothing
        /// left of the old one.
        /// </summary>
        public static (string Html, IReadOnlyList<string> StyleIds) WithoutField(string html, string code)
        {
            var ids = new List<string>();
            var kept = new StringBuilder();
            var from = 0;
            var found = false;
            foreach (Match match in FieldTag().Matches(html))
            {
                var attributes = match.Groups["attrs"].Value;
                if (!string.Equals(Attribute(attributes, "name"), code, StringComparison.OrdinalIgnoreCase))
                    continue;
                found = true;
                if (Attribute(attributes, "data-bpm-id") is string id)
                    ids.Add(id);
                var (start, end) = (match.Index, match.Index + match.Length);
                var lineStart = start == 0 ? 0 : html.LastIndexOf('\n', start - 1) + 1;
                var lineEnd = html.IndexOf('\n', end) is var newline and >= 0 ? newline + 1 : html.Length;
                if (lineStart >= from && string.IsNullOrWhiteSpace(html[lineStart..start]) && string.IsNullOrWhiteSpace(html[end..lineEnd]))
                    (start, end) = (lineStart, lineEnd);
                kept.Append(html, from, start - from);
                from = end;
            }
            if (!found)
                return (html, ids);
            kept.Append(html, from, html.Length - from);
            return (kept.ToString(), ids);
        }

        /// <summary>The style ids (data-bpm-id) of the field's elements on the page (Go to code: its rule in page.css).</summary>
        public static IReadOnlyList<string> StyleIds(string html, string code) => WithoutField(html, code).StyleIds;

        /// <summary>Whether an element of the page carries this style id (data-bpm-id).</summary>
        public static bool HasStyleId(string html, string id) =>
            Regex.IsMatch(html, $@"\sdata-bpm-id\s*=\s*[""']{Regex.Escape(id)}[""']", RegexOptions.IgnoreCase);

        private static string? Attribute(string attributes, string name)
        {
            var match = Regex.Match(attributes, $@"(?:^|\s){name}\s*=\s*(?:""(?<v>[^""]*)""|'(?<v>[^']*)'|(?<v>[^\s>]+))", RegexOptions.IgnoreCase);
            return match.Success ? WebUtility.HtmlDecode(match.Groups["v"].Value) : null;
        }

        // <bpm-field …></bpm-field> or <bpm-field … />
        [GeneratedRegex(@"<bpm-field(?<attrs>(?:\s+[^>]*?)?)\s*(?:/>|>\s*</bpm-field\s*>)", RegexOptions.IgnoreCase)]
        private static partial Regex FieldTag();

        // data-bpm-hide="<step id>,…": the steps a piece is hidden on (the page designer writes it).
        [GeneratedRegex(@"\s+data-bpm-hide\s*=\s*""(?<steps>[^""]*)""", RegexOptions.IgnoreCase)]
        private static partial Regex HideAttribute();

        // A field="…" written in the file is replaced by the one the name resolves to.
        [GeneratedRegex(@"\s+field\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+)", RegexOptions.IgnoreCase)]
        private static partial Regex FieldAttribute();
    }

    /// <summary>
    /// page.css as the page designer keeps it (FrontEnd ts/screens/page-style.ts writes it, the one place that knows the CSS of a
    /// setting): the author's CSS around one block of the designer's - "/* bpm:designer begin …" to "/* bpm:designer end */" -
    /// holding a rule per styled element, <c>.bpm-page-root [data-bpm-id="x"] { … }</c> (x: the element's data-bpm-id in
    /// page.html), and one for the page itself. The backend only takes an element's rule out of the block when the element goes
    /// with a deleted field, and finds lines; it never writes a setting, and never touches the author's CSS.
    /// </summary>
    public static partial class PageCss
    {
        public const string BlockStart = "/* bpm:designer begin";
        public const string BlockEnd = "/* bpm:designer end */";

        /// <summary>
        /// The text without the designer's rules of these elements (their hand-written declarations too); the block goes when no
        /// rule is left in it, as the designer leaves it out of a page with no style of its own. The text itself when it has
        /// none of them.
        /// </summary>
        public static string WithoutRules(string css, IReadOnlyCollection<string> ids)
        {
            var start = css.IndexOf(BlockStart, StringComparison.Ordinal);
            var end = start < 0 ? -1 : css.IndexOf(BlockEnd, start, StringComparison.Ordinal);
            if (ids.Count == 0 || end < 0)
                return css;
            var block = css[start..end];
            var kept = ElementRule().Replace(block, rule => ids.Contains(rule.Groups["id"].Value) ? string.Empty : rule.Value);
            if (kept == block)
                return css;
            if (AnyRule().IsMatch(kept))
                return css[..start] + kept + css[end..];
            // No rule left: the block goes, the author's CSS around it as it was.
            var newline = css.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var before = css[..start].TrimEnd();
            var after = css[(end + BlockEnd.Length)..].TrimStart('\r', '\n');
            if (after.Trim().Length == 0)
                return before.Length == 0 ? string.Empty : before + newline;
            return before.Length == 0 ? after : before + newline + newline + after;
        }

        /// <summary>The lines (0-based) of the designer's block's first and last line, or null when the file has none.</summary>
        public static (int Begin, int End)? Block(IReadOnlyList<string> lines)
        {
            for (var begin = 0; begin < lines.Count; begin++)
            {
                if (!lines[begin].Contains(BlockStart, StringComparison.Ordinal))
                    continue;
                for (var end = begin; end < lines.Count; end++)
                    if (lines[end].Contains(BlockEnd, StringComparison.Ordinal))
                        return (begin, end);
                return null;
            }
            return null;
        }

        /// <summary>The text an element's rule names it by (the line of its rule holds it).</summary>
        public static string Selector(string id) => $"[data-bpm-id=\"{id}\"]";

        // An element's rule, with the spaces before it and the line end after it.
        [GeneratedRegex(@"[ \t]*\.bpm-page-root\s+\[data-bpm-id=""(?<id>[^""]+)""\]\s*\{[^}]*\}[ \t]*(?:\r?\n)?")]
        private static partial Regex ElementRule();

        // Any rule the designer's block holds: an element's or the page's own.
        [GeneratedRegex(@"\.bpm-page-root(?:\s+\[data-bpm-id=""[^""]+""\])?\s*\{")]
        private static partial Regex AnyRule();
    }
}
