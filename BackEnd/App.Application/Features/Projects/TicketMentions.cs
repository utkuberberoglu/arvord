using App.Application.Contracts.Persistence;
using App.Application.Features.Chat;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The one place a ticket's mentions are written (user decision 2026-10-27): the people a text names (a rich text's mentions,
    /// RichText.MentionsOf; a plain text's &lt;@Id&gt;), kept as rows (ProjectTicketMentions) so that "where was I mentioned" is found
    /// without reading the texts. Whoever writes the text calls it in the same save - TicketBook for the description,
    /// TicketService for comments; it only stages the rows. Someone named again keeps their row (and so when they were
    /// first mentioned there); someone no longer named loses it; someone new gets one - and is returned, to be told.
    /// </summary>
    public interface ITicketMentions
    {
        /// <summary>The description's mentions after it was set; change: the change that set it (null: the ticket being opened).</summary>
        Task<List<Guid>> DescriptionAsync(Guid ticketId, string? text, Guid? changeId);

        /// <summary>A comment's mentions after it was written or edited.</summary>
        Task<List<Guid>> CommentAsync(Guid ticketId, Guid commentId, string text);
    }

    public sealed class TicketMentions(
        IGenericRepository<ProjectTicketMention> mentionRepository,
        IUserRepository userRepository) : ITicketMentions
    {
        public Task<List<Guid>> DescriptionAsync(Guid ticketId, string? text, Guid? changeId) =>
            SyncAsync(ticketId, null, changeId, text);

        public Task<List<Guid>> CommentAsync(Guid ticketId, Guid commentId, string text) =>
            SyncAsync(ticketId, commentId, null, text);

        private async Task<List<Guid>> SyncAsync(Guid ticketId, Guid? commentId, Guid? changeId, string? text)
        {
            List<Guid> named = RichText.MentionsOf(text).ToList();
            // Only people there are (a removed one is mentioned no more).
            HashSet<Guid> people = named.Count == 0 ? [] : userRepository.Where(u => named.Contains(u.Id) && !u.Isdeleted).Select(u => u.Id).ToHashSet();
            var rows = mentionRepository.Where(m => m.Projectticketid == ticketId && m.Projectticketcommentid == commentId).ToList();
            foreach (var gone in rows.Where(r => !people.Contains(r.Userid)))
                mentionRepository.Delete(gone);
            var added = people.Except(rows.Select(r => r.Userid)).ToList();
            foreach (var userId in added)
            {
                await mentionRepository.AddAsync(new ProjectTicketMention
                {
                    Id = Guid.NewGuid(),
                    Projectticketid = ticketId,
                    Projectticketcommentid = commentId,
                    Projectticketchangeid = changeId,
                    Userid = userId
                });
            }
            return added;
        }
    }
}
