using App.Application.Features.Versions;
using System.Text;
using System.Text.RegularExpressions;

namespace App.Application.Features.Chat
{
    /// <summary>
    /// What a message's text holds, the one place for it (user decision 2026-10-15). A mention is written in it as
    /// &lt;@person's Id&gt; - stored by Id, shown with the person's current name. The text searched is the message with its
    /// mentions as names, normalized like the archive's (SearchText), so a search finds the same words either way. A
    /// reaction is one short emoji: no letters, digits or spaces.
    /// </summary>
    public static partial class MessageText
    {
        private const int EmojiLength = 32;

        /// <summary>
        /// The reactions offered - on the web, on phones and in meetings (ChatDto / MeetingDto.Reactions): the one list.
        /// Any other short emoji is still taken (EmojiOf); a meeting shows only these.
        /// </summary>
        public static readonly IReadOnlyList<string> Palette = ["👍", "❤️", "😂", "🎉", "👀", "✅", "🙏", "😮"];

        [GeneratedRegex(@"<@([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>", RegexOptions.CultureInvariant)]
        private static partial Regex MentionPattern();

        /// <summary>The people the text mentions, each once.</summary>
        public static IReadOnlyList<Guid> MentionsOf(string body) =>
            MentionPattern().Matches(body).Select(m => Guid.Parse(m.Groups[1].Value)).Distinct().ToList();

        /// <summary>The text as people read it: mentions as "@Name" (names: the people's current names).</summary>
        public static string PlainOf(string body, IReadOnlyDictionary<Guid, string> names) =>
            MentionPattern().Replace(body, m =>
                Guid.TryParse(m.Groups[1].Value, out var id) && names.TryGetValue(id, out var name) ? $"@{name}" : "@Unknown");

        /// <summary>The text to search: as people read it (PlainOf), normalized; null when empty.</summary>
        public static string? SearchTextOf(string body, IReadOnlyDictionary<Guid, string> names)
        {
            var text = SearchText.Normalize(PlainOf(body, names));
            return text.Length == 0 ? null : text;
        }

        /// <summary>A reaction as it is kept (trimmed), or null when it is not one short emoji.</summary>
        public static string? EmojiOf(string? emoji)
        {
            var clean = emoji?.Trim() ?? string.Empty;
            if (clean.Length == 0 || clean.Length > EmojiLength)
                return null;
            foreach (var rune in clean.EnumerateRunes())
                if (Rune.IsLetterOrDigit(rune) || Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
                    return null;
            return clean;
        }
    }
}
