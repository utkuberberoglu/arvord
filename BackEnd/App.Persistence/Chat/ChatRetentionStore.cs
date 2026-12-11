using App.Application.Features.Chat;
using App.Application.Features.Files;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Chat
{
    /// <summary>
    /// The chat's retention, in bulk (IChatRetention): whole threads at a time, each batch in one transaction, through EF
    /// (no engine's own SQL). Attachments' files go after the batch (IFileCleanup: one that something else still points at
    /// stays).
    /// </summary>
    public sealed class ChatRetentionStore(AppDbContext db, IFileCleanup files) : IChatRetention
    {
        // Threads deleted in one transaction (a first run on a large chat goes in several).
        private const int Batch = 500;

        public async Task<int> DeleteOlderThanAsync(DateTime cutoff)
        {
            var deleted = 0;
            while (true)
            {
                // Main-flow messages older than the cutoff whose replies are all older too.
                var roots = await db.ChannelMessages
                    .Where(m => m.Parentmessageid == null && m.Createdat < cutoff
                        && !db.ChannelMessages.Any(r => r.Parentmessageid == m.Id && r.Createdat >= cutoff))
                    .OrderBy(m => m.Createdat).ThenBy(m => m.Id)
                    .Select(m => m.Id)
                    .Take(Batch)
                    .ToListAsync();
                if (roots.Count == 0)
                    return deleted;
                var (count, attached) = await DeleteThreadsAsync(roots);
                deleted += count;
                await files.ForgetAsync(attached);
            }
        }

        // The threads and everything that hangs on their messages; the attachments' files, to delete next.
        private async Task<(int Count, List<Guid> Files)> DeleteThreadsAsync(List<Guid> roots)
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var messages = await db.ChannelMessages
                .Where(m => roots.Contains(m.Id) || (m.Parentmessageid != null && roots.Contains(m.Parentmessageid.Value)))
                .Select(m => m.Id)
                .ToListAsync();
            var attached = await db.ChannelMessageFiles
                .Where(f => messages.Contains(f.Channelmessageid))
                .Select(f => f.Fileid)
                .ToListAsync();
            // A meeting's card goes with its meeting and who was in it.
            var meetings = await db.Meetings.Where(m => messages.Contains(m.Channelmessageid)).Select(m => m.Id).ToListAsync();
            await db.MeetingParticipants.Where(p => meetings.Contains(p.Meetingid)).ExecuteDeleteAsync();
            await db.Meetings.Where(m => meetings.Contains(m.Id)).ExecuteDeleteAsync();
            await db.ChannelMessageReactions.Where(r => messages.Contains(r.Channelmessageid)).ExecuteDeleteAsync();
            await db.ChannelMessageMentions.Where(n => messages.Contains(n.Channelmessageid)).ExecuteDeleteAsync();
            await db.ChannelMessageVersions.Where(v => messages.Contains(v.Channelmessageid)).ExecuteDeleteAsync();
            await db.ChannelMessageFiles.Where(f => messages.Contains(f.Channelmessageid)).ExecuteDeleteAsync();
            // Replies before the messages they are under (they point at them).
            await db.ChannelMessages.Where(m => m.Parentmessageid != null && roots.Contains(m.Parentmessageid.Value)).ExecuteDeleteAsync();
            await db.ChannelMessages.Where(m => roots.Contains(m.Id)).ExecuteDeleteAsync();
            await transaction.CommitAsync();
            return (messages.Count, attached);
        }
    }
}
