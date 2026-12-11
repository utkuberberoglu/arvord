using App.Application.Contracts.Persistence;
using App.Application.Features.Chat;
using App.Application.Features.Processes;
using App.Domain.Entities;

namespace App.Application.Features.Meetings
{
    /// <summary>
    /// The one gate meetings are written through (user decision 2026-10-15): one started - its card goes into the channel
    /// through the channel's own book, and the meeting with it, in one transaction -, someone came in or went, the ones
    /// nobody has been in for a while ended, everyone out when the media server starts again.
    /// </summary>
    public interface IMeetingBook
    {
        Task<(Meeting? Meeting, ChannelMessage? Card, ChatProblem? Problem)> StartAsync(Guid channelId, User actor, ChannelPeople directory);

        Task JoinedAsync(Guid meetingId, Guid actorId);

        Task LeftAsync(Guid meetingId, Guid actorId);

        /// <summary>The meetings nobody has been in for this long: ended at the moment the last one left (or it was started). They are returned.</summary>
        Task<List<Meeting>> EndIdleAsync(DateTime now, TimeSpan empty);

        /// <summary>Nobody is in any meeting (the media server started again): every open row is closed now.</summary>
        Task CloseOpenAsync(DateTime now);
    }

    public class MeetingBook(
        IChannelBook channels,
        IGenericRepository<Meeting> meetingRepository,
        IGenericRepository<MeetingParticipant> participantRepository,
        IProcessDataStore dataStore,
        IUnitOfWork unitOfWork) : IMeetingBook
    {
        public async Task<(Meeting? Meeting, ChannelMessage? Card, ChatProblem? Problem)> StartAsync(Guid channelId, User actor, ChannelPeople directory)
        {
            await using var transaction = await dataStore.BeginAsync();
            // The card's text, in the company's language when it starts: what is searched, and what a notification about it says.
            var (card, problem) = await channels.PostAsync(channelId, App.Application.Texts.Text.Of("meetings.cardText"), null, null, actor, directory);
            if (problem is not null)
                return (null, null, problem);
            var meeting = new Meeting { Id = Guid.NewGuid(), Channelmessageid = card!.Id };
            await meetingRepository.AddAsync(meeting);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (meeting, card, null);
        }

        public async Task JoinedAsync(Guid meetingId, Guid actorId)
        {
            await participantRepository.AddAsync(new MeetingParticipant
            {
                Id = Guid.NewGuid(),
                Meetingid = meetingId,
                Actorid = actorId,
                Joinedat = DateTime.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
        }

        public async Task LeftAsync(Guid meetingId, Guid actorId)
        {
            var open = participantRepository.Where(p => p.Meetingid == meetingId && p.Actorid == actorId && p.Leftat == null).ToList();
            if (open.Count == 0)
                return;
            await CloseAsync(open, DateTime.UtcNow);
        }

        public async Task<List<Meeting>> EndIdleAsync(DateTime now, TimeSpan empty)
        {
            var since = now - empty;
            // The running ones nobody is in, with the moment the last one left (or it was started, when nobody came).
            var idle = meetingRepository
                .Where(m => m.Endedat == null && !m.Participants.Any(p => p.Leftat == null))
                .Select(m => new { m.Id, Last = m.Participants.Max(p => p.Leftat) ?? m.Message!.Createdat })
                .ToList()
                .Where(m => m.Last < since)
                .ToDictionary(m => m.Id, m => m.Last);
            if (idle.Count == 0)
                return [];
            var ids = idle.Keys.ToList();
            var meetings = meetingRepository.Where(m => ids.Contains(m.Id)).ToList();
            foreach (var meeting in meetings)
            {
                meeting.Endedat = idle[meeting.Id];
                meetingRepository.Update(meeting);
            }
            await unitOfWork.SaveChangesAsync();
            return meetings;
        }

        public async Task CloseOpenAsync(DateTime now)
        {
            var open = participantRepository.Where(p => p.Leftat == null).ToList();
            if (open.Count > 0)
                await CloseAsync(open, now);
        }

        private async Task CloseAsync(List<MeetingParticipant> rows, DateTime now)
        {
            foreach (var row in rows)
            {
                row.Leftat = now;
                participantRepository.Update(row);
            }
            await unitOfWork.SaveChangesAsync();
        }
    }
}
