using App.Application.Contracts.Persistence;
using App.Application.Features.Chat;
using App.Application.Features.Versions;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// Finding tickets by their words (2026-11-06, the work tracker at full parity: words find tickets the way they find
    /// processes and messages): the words of a query in ProjectTickets.SearchText (title and description) and in the
    /// comments' SearchText, over each database's full-text index - so behind this interface, one class per database
    /// (App.Persistence/Engines/&lt;Name&gt;/). No LIKE fallback: without the index the search says so.
    /// </summary>
    public interface ITicketSearch
    {
        /// <summary>Null when searching works; otherwise why not (for the user).</summary>
        Task<string?> UnavailableReasonAsync();

        /// <summary>
        /// The tickets of these projects (not removed) whose title, description or a comment (not removed) has every word
        /// (normalized like SearchText), the latest changed first.
        /// </summary>
        Task<List<Guid>> FindAsync(IReadOnlyList<string> words, IReadOnlyCollection<Guid> projectIds, int take);
    }

    /// <summary>
    /// The one place a ticket's or a comment's searched text is made: the texts as people read them (a mention as the
    /// person's name, RichText.PlainOf - a rich text's words, its tables and code too), normalized like every searched text (SearchText.Normalize); null when empty.
    /// TicketBook writes a ticket's with its title and description, the comment writer a comment's with its body.
    /// </summary>
    public interface ITicketSearchText
    {
        string? Of(params string?[] texts);
    }

    public sealed class TicketSearchText(IUserRepository userRepository) : ITicketSearchText
    {
        public string? Of(params string?[] texts)
        {
            var parts = texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).ToList();
            var ids = parts.SelectMany(RichText.MentionsOf).Distinct().ToList();
            var names = ids.Count == 0
                ? new Dictionary<Guid, string>()
                : userRepository.Where(u => ids.Contains(u.Id)).ToList().ToDictionary(u => u.Id, PersonName.Of);
            var text = SearchText.Normalize(string.Join(" ", parts.Select(p => RichText.PlainOf(p, names))));
            return text.Length == 0 ? null : text;
        }
    }
}
