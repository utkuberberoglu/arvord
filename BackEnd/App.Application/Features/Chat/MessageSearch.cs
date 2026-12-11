namespace App.Application.Features.Chat
{
    /// <summary>
    /// Searching messages (user decision 2026-10-15: the archive's way): the words of a query in ChannelMessages.SearchText
    /// over a full-text index - a database's own engine, so it is behind this interface (SQL Server today, PostgreSQL
    /// later). No LIKE fallback: without the index the search says so.
    /// </summary>
    public interface IMessageSearch
    {
        /// <summary>Null when searching works; otherwise why not (for the user).</summary>
        Task<string?> UnavailableReasonAsync();

        /// <summary>
        /// The messages in these channels (not removed) whose search text has every word (normalized like SearchText),
        /// newest first.
        /// </summary>
        Task<List<Guid>> FindAsync(IReadOnlyList<string> words, IReadOnlyCollection<Guid> channelIds, int take);
    }
}
