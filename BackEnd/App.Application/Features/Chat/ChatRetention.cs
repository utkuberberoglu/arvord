namespace App.Application.Features.Chat
{
    /// <summary>
    /// Ends the chat's retention (user decision 2026-10-15; Chat:RetentionDays, run by the timers): a thread - a main-flow
    /// message and its replies - goes as a whole once its last message is older than the cutoff, with its reactions,
    /// mentions, earlier texts, attachments and meetings (a card's meeting and who was in it). An attachment's file goes
    /// too, unless something else still uses it (a
    /// ticket, a process table: the database keeps it); its content goes when no file is left with the same content.
    /// Infrastructure: deleted in bulk, in batches.
    /// </summary>
    public interface IChatRetention
    {
        /// <summary>How many messages were deleted.</summary>
        Task<int> DeleteOlderThanAsync(DateTime cutoff);
    }
}
