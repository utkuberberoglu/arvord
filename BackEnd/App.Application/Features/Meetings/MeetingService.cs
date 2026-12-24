using App.Application.Contracts.Persistence;
using App.Application.Features.Chat;
using App.Application.Features.Projects;
using App.Application.Features.Realtime;
using App.Application.Features.Reports;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Meetings
{
    /// <summary>A meeting as its page shows it.</summary>
    public record MeetingDto
    {
        public Guid Id { get; set; }
        /// <summary>The reactions offered in the meeting (MessageText.Palette); a reaction from elsewhere is not shown.</summary>
        public List<string> Reactions { get; set; } = [.. App.Application.Features.Chat.MessageText.Palette];
        /// <summary>The conversation it was started in, when the caller can see it (null: they came by a shared link).</summary>
        public Guid? ChannelId { get; set; }
        public string? ChannelKind { get; set; }
        /// <summary>The conversation's name as the caller's sidebar shows it (empty when they cannot see it).</summary>
        public string ChannelName { get; set; } = string.Empty;
        public string StartedBy { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public bool IsEnded { get; set; }
        public DateTime? EndedAt { get; set; }
        /// <summary>The people in it now.</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>The caller may go in now; Problem: why not.</summary>
        public bool CanJoin { get; set; }
        public string? Problem { get; set; }
        /// <summary>The caller runs it: lets people in, locks it, turns microphones off, lowers hands, puts people out, sees who came.</summary>
        public bool IsHost { get; set; }
        /// <summary>Locked: nobody comes in by the link alone - they knock, and a host lets them in.</summary>
        public bool IsLocked { get; set; }
        /// <summary>The people in it now who run it.</summary>
        public List<Guid> Hosts { get; set; } = new();
        /// <summary>Who is knocking, the first first (shown to a host only).</summary>
        public List<PersonOptionDto> Knocking { get; set; } = new();
        /// <summary>The caller at the door: "Waiting" (knocking) or "TurnedAway"; null: neither.</summary>
        public string? Door { get; set; }
        /// <summary>The meeting's chat - its card's thread -, when the caller may read it (they see the conversation, or are in the meeting now).</summary>
        public MeetingChatDto? Chat { get; set; }
    }

    /// <summary>Where a meeting's chat is: its card (the thread's message) and the card's conversation.</summary>
    public record MeetingChatDto
    {
        public Guid ChannelId { get; set; }
        public Guid ThreadId { get; set; }
    }

    /// <summary>
    /// What the browser goes in with: the path its media connection opens at (on this server) and its pass. Waiting: the
    /// meeting is locked and the caller is knocking (no pass yet; news "meeting.room" tells them when a host answered).
    /// </summary>
    public record MeetingJoinDto
    {
        public string Path { get; set; } = string.Empty;
        public string Pass { get; set; } = string.Empty;
        public bool Waiting { get; set; }
    }

    /// <summary>One person who came: when first, when they last left (null: in it now), how long in all, how many times.</summary>
    public record MeetingAttendeeDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime FirstJoined { get; set; }
        public DateTime? LastLeft { get; set; }
        public bool IsIn { get; set; }
        public int Minutes { get; set; }
        public int Joins { get; set; }
    }

    /// <summary>Who came to a meeting, the first first; ExportFormats: the files it can be downloaded as.</summary>
    public record MeetingAttendanceDto
    {
        public List<MeetingAttendeeDto> People { get; set; } = new();
        public List<string> ExportFormats { get; set; } = new();
    }

    public record LockMeetingRequest(bool Locked);

    /// <summary>A meeting's own news (IRealtime): to the people in it and at its door.</summary>
    public static class MeetingNews
    {
        /// <summary>{ meetingId }: someone came, went or knocked, it was locked or opened, a host answered the door.</summary>
        public const string Room = "meeting.room";
    }

    public interface IMeetingService
    {
        Task<ServiceResult<MeetingDto>> GetAsync(Guid meetingId);
        Task<ServiceResult<MeetingJoinDto>> JoinAsync(Guid meetingId);

        /// <summary>A host locks or opens the meeting (opening it lets in whoever was knocking).</summary>
        Task<ServiceResult<MeetingDto>> LockAsync(Guid meetingId, LockMeetingRequest request);
        /// <summary>The caller stops asking to come in (Cancel at a locked meeting's door): the hosts no longer see them.</summary>
        Task<ServiceResult<MeetingDto>> LeaveDoorAsync(Guid meetingId);
        Task<ServiceResult<MeetingDto>> LetInAsync(Guid meetingId, Guid userId);
        Task<ServiceResult<MeetingDto>> TurnAwayAsync(Guid meetingId, Guid userId);
        Task<ServiceResult<MeetingDto>> MuteAsync(Guid meetingId, Guid userId);
        /// <summary>Everyone's microphone off but the host's own.</summary>
        Task<ServiceResult<MeetingDto>> MuteAllAsync(Guid meetingId);
        Task<ServiceResult<MeetingDto>> LowerHandAsync(Guid meetingId, Guid userId);
        Task<ServiceResult<MeetingDto>> RemoveAsync(Guid meetingId, Guid userId);

        /// <summary>Who came, for a host.</summary>
        Task<ServiceResult<MeetingAttendanceDto>> AttendanceAsync(Guid meetingId);
        Task<ServiceResult<ReportFile>> AttendanceFileAsync(Guid meetingId, string? format);

        /// <summary>Why the pass's person may not go in now (null: they may) - asked when their media connection opens.</summary>
        Task<string?> RefusalAsync(MediaPass pass);

        /// <summary>The person's media connection opened, or (a little after it) closed for good.</summary>
        Task JoinedAsync(MediaPass pass);
        Task LeftAsync(MediaPass pass);

        /// <summary>Ends the meetings nobody has been in for Meetings:EmptyMinutes (the timers ask).</summary>
        Task EndIdleAsync();

        /// <summary>The media server started again: nobody is in any meeting.</summary>
        Task ResetAsync();
    }

    /// <summary>
    /// A meeting's page and its comings and goings (user decision 2026-10-15). Who may go in: anyone in the organization
    /// with the link - also into a private channel's meeting -, while it has not ended and meetings run on this server
    /// (RefusalOf, the one rule); a locked meeting only who a host let in (MeetingDoor). Who runs it (user decision
    /// 2026-10-27): whoever started it and whoever runs its conversation (ChannelAccess's CanManage) - HostOf, the one
    /// rule. Who sees its card and hears about it: the conversation's people (the chat's rule). Each coming and going is
    /// told to them (ChatNews.MeetingChanged) so the card follows, and to the people in it and at its door (MeetingNews.Room).
    /// </summary>
    public class MeetingService(
        IChannelAccess access,
        IMeetingBook book,
        IMediaServer media,
        MeetingDoor doors,
        IRealtime realtime,
        IUserRepository userRepository,
        IGenericRepository<Meeting> meetingRepository,
        IGenericRepository<MeetingParticipant> participantRepository,
        IGenericRepository<ChannelMessage> messageRepository,
        IGenericRepository<Channel> channelRepository,
        IGenericRepository<ChannelMember> memberRepository,
        IEnumerable<IReportExporter> exporters,
        IOptions<MeetingOption> options) : IMeetingService
    {
        /// <summary>Where the browsers' media connections open (WebApp.API relays it to the media server).</summary>
        public const string MediaPath = "/api/Meetings/Media";
        private static string NotFound => Text.Of("meetings.notFound");
        private static string ChooseWho => Text.Of("common.signIn");
        private static string OnlyHosts => Text.Of("meetings.onlyHosts");
        private static string Locked => Text.Of("meetings.locked");

        // The caller and the meeting: its card, its conversation, the organization; Sees: the caller sees the conversation.
        private sealed record Scene(User User, Meeting Meeting, ChannelMessage Card, Channel Channel, ChannelPeople People, bool Sees, bool Host);

        public async Task<ServiceResult<MeetingDto>> GetAsync(Guid meetingId)
        {
            var (scene, problem) = await OpenAsync<MeetingDto>(meetingId);
            return problem ?? ServiceResult<MeetingDto>.Success(Dto(scene!));
        }

        public async Task<ServiceResult<MeetingJoinDto>> JoinAsync(Guid meetingId)
        {
            var (scene, problem) = await OpenAsync<MeetingJoinDto>(meetingId);
            if (problem is not null)
                return problem;
            var (user, meeting, _, _, _, _, host) = scene!;
            if (RefusalOf(meeting, user) is string why)
                return ServiceResult<MeetingJoinDto>.Fail(why, HttpStatusCode.Conflict);
            if (doors.IsLocked(meeting.Id) && !host && doors.StateOf(meeting.Id, user.Id) != DoorState.LetIn && !IsInside(meeting.Id, user.Id))
            {
                doors.Knock(meeting.Id, user.Id);
                TellRoom(meeting.Id, [user.Id]);
                return ServiceResult<MeetingJoinDto>.Success(new MeetingJoinDto { Waiting = true });
            }
            return ServiceResult<MeetingJoinDto>.Success(new MeetingJoinDto
            {
                Path = media.ClientPath,
                Pass = media.PassFor(meeting.Id, user.Id, PersonName.Of(user))
            });
        }

        public Task<ServiceResult<MeetingDto>> LockAsync(Guid meetingId, LockMeetingRequest request) =>
            HostAsync(meetingId, scene =>
            {
                if (request.Locked)
                {
                    doors.Lock(meetingId);
                    TellRoom(meetingId, []);
                }
                else
                    TellRoom(meetingId, doors.Unlock(meetingId)); // whoever was knocking is in now
                return Task.FromResult<string?>(null);
            });

        public async Task<ServiceResult<MeetingDto>> LeaveDoorAsync(Guid meetingId)
        {
            var (scene, problem) = await OpenAsync<MeetingDto>(meetingId);
            if (problem is not null)
                return problem;
            if (doors.StopKnocking(meetingId, scene!.User.Id))
                TellRoom(meetingId, []);
            return await GetAsync(meetingId);
        }

        public Task<ServiceResult<MeetingDto>> LetInAsync(Guid meetingId, Guid userId) =>
            HostAsync(meetingId, _ => Task.FromResult(Answer(meetingId, userId, doors.LetIn(meetingId, userId))));

        public Task<ServiceResult<MeetingDto>> TurnAwayAsync(Guid meetingId, Guid userId) =>
            HostAsync(meetingId, _ => Task.FromResult(Answer(meetingId, userId, doors.TurnAway(meetingId, userId))));

        // The knocker hears the answer (and the hosts that it was given).
        private string? Answer(Guid meetingId, Guid userId, bool done)
        {
            if (!done)
                return Text.Of("meetings.notKnocking");
            TellRoom(meetingId, [userId]);
            return null;
        }

        public Task<ServiceResult<MeetingDto>> MuteAsync(Guid meetingId, Guid userId) =>
            HostAsync(meetingId, async _ =>
            {
                await media.MuteAsync(meetingId, userId);
                return null;
            });

        public Task<ServiceResult<MeetingDto>> MuteAllAsync(Guid meetingId) =>
            HostAsync(meetingId, async scene =>
            {
                await media.MuteAllAsync(meetingId, scene.User.Id);
                return null;
            });

        public Task<ServiceResult<MeetingDto>> LowerHandAsync(Guid meetingId, Guid userId) =>
            HostAsync(meetingId, async _ =>
            {
                await media.LowerHandAsync(meetingId, userId);
                return null;
            });

        public Task<ServiceResult<MeetingDto>> RemoveAsync(Guid meetingId, Guid userId) =>
            HostAsync(meetingId, async scene =>
            {
                if (userId == scene.User.Id)
                    return Text.Of("meetings.leaveYourself");
                await media.RemoveAsync(meetingId, userId);
                return null;
            });

        public async Task<ServiceResult<MeetingAttendanceDto>> AttendanceAsync(Guid meetingId)
        {
            var (scene, problem) = await OpenAsync<MeetingAttendanceDto>(meetingId);
            if (problem is not null)
                return problem;
            if (!scene!.Host)
                return ServiceResult<MeetingAttendanceDto>.Fail(OnlyHosts, HttpStatusCode.Forbidden);
            return ServiceResult<MeetingAttendanceDto>.Success(new MeetingAttendanceDto
            {
                People = AttendeesOf(scene),
                ExportFormats = exporters.Select(e => e.Format).ToList()
            });
        }

        public async Task<ServiceResult<ReportFile>> AttendanceFileAsync(Guid meetingId, string? format)
        {
            var exporter = exporters.FirstOrDefault(e => string.Equals(e.Format, format, StringComparison.OrdinalIgnoreCase));
            if (exporter is null)
                return ServiceResult<ReportFile>.Fail(Text.Of("common.chooseFileFormat"));
            var (scene, problem) = await OpenAsync<ReportFile>(meetingId);
            if (problem is not null)
                return problem;
            if (!scene!.Host)
                return ServiceResult<ReportFile>.Fail(OnlyHosts, HttpStatusCode.Forbidden);
            var rows = AttendeesOf(scene).Select(a => new { a.Name, a.FirstJoined, a.LastLeft, a.Minutes, a.Joins }).ToList();
            var table = ReportTable.From(Text.Of("meetings.attendance"), ["Name", "FirstJoined", "LastLeft", "Minutes", "Joins"],
                [Text.Of("meetings.name"), Text.Of("meetings.firstJoined"), Text.Of("meetings.lastLeft"), Text.Of("meetings.minutesIn"), Text.Of("meetings.timesJoined")], rows);
            var day = scene.Card.Createdat.ToString("yyyy-MM-dd");
            return ServiceResult<ReportFile>.Success(new ReportFile(table, exporter, $"{Text.Of("meetings.attendance")} {day}.{exporter.Extension}"));
        }

        public async Task<string?> RefusalAsync(MediaPass pass)
        {
            var user = await userRepository.GetByIdAsync(pass.UserId);
            var meeting = meetingRepository.Where(m => m.Id == pass.MeetingId).FirstOrDefault();
            if (user is null || meeting is null)
                return NotFound;
            if (RefusalOf(meeting, user) is string why)
                return why;
            if (!doors.IsLocked(meeting.Id) || doors.StateOf(meeting.Id, user.Id) == DoorState.LetIn || IsInside(meeting.Id, user.Id))
                return null;
            var (card, channel, people) = await WhereAsync(meeting);
            return HostOf(card, channel, people, user) ? null : Locked;
        }

        public async Task JoinedAsync(MediaPass pass)
        {
            await book.JoinedAsync(pass.MeetingId, pass.UserId);
            await TellAsync([pass.MeetingId]);
            TellRoom(pass.MeetingId, []);
        }

        public async Task LeftAsync(MediaPass pass)
        {
            await book.LeftAsync(pass.MeetingId, pass.UserId);
            // The last host went: nobody could let anyone in, so the meeting opens (whoever was knocking comes in).
            List<Guid> letIn = [];
            if (doors.IsLocked(pass.MeetingId) && meetingRepository.Where(m => m.Id == pass.MeetingId).FirstOrDefault() is { } meeting)
            {
                var (card, channel, people) = await WhereAsync(meeting);
                if (HostsIn(meeting.Id, card, channel, people).Count == 0)
                    letIn = doors.Unlock(meeting.Id);
            }
            await TellAsync([pass.MeetingId]);
            TellRoom(pass.MeetingId, letIn);
        }

        public async Task EndIdleAsync()
        {
            var ended = await book.EndIdleAsync(DateTime.UtcNow, TimeSpan.FromMinutes(Math.Max(1, options.Value.EmptyMinutes)));
            if (ended.Count == 0)
                return;
            foreach (var meeting in ended)
            {
                TellRoom(meeting.Id, []); // the ones still at the door hear that it ended
                doors.Forget(meeting.Id);
            }
            await TellAsync(ended.Select(m => m.Id).ToList());
        }

        public Task ResetAsync()
        {
            doors.ForgetAll();
            return book.CloseOpenAsync(DateTime.UtcNow);
        }

        // Who may go in (user decision 2026-10-15): anyone in the organization with the link, while the meeting has not
        // ended and meetings run on this server.
        private string? RefusalOf(Meeting meeting, User user) =>
            user.Isdeleted ? Text.Of("meetings.cannotJoin")
            : meeting.Endedat is not null ? Text.Of("meetings.ended")
            : !media.IsRunning ? Text.Of("meetings.notAvailable")
            : null;

        // Who runs a meeting (user decision 2026-10-27): whoever started it, and whoever runs its conversation.
        private bool HostOf(ChannelMessage card, Channel channel, ChannelPeople people, User user) =>
            card.Actorid == user.Id || people.RightsOf(channel, user, access.MemberOf(channel.Id, user.Id)).CanManage;

        // The caller, the meeting and who the caller is there.
        private async Task<(Scene? Scene, ServiceResult<T>? Problem)> OpenAsync<T>(Guid meetingId)
        {
            var user = await access.CallerAsync();
            if (user is null)
                return (null, ServiceResult<T>.Fail(ChooseWho, HttpStatusCode.Forbidden));
            var meeting = meetingRepository.Where(m => m.Id == meetingId).FirstOrDefault();
            if (meeting is null)
                return (null, ServiceResult<T>.Fail(NotFound, HttpStatusCode.NotFound));
            var (card, channel, people) = await WhereAsync(meeting);
            var sees = people.RightsOf(channel, user, access.MemberOf(channel.Id, user.Id)).CanSee;
            return (new Scene(user, meeting, card, channel, people, sees, HostOf(card, channel, people, user)), null);
        }

        private async Task<(ChannelMessage Card, Channel Channel, ChannelPeople People)> WhereAsync(Meeting meeting)
        {
            var card = messageRepository.Where(m => m.Id == meeting.Channelmessageid).First();
            var channel = channelRepository.Where(c => c.Id == card.Channelid).First();
            return (card, channel, await access.LoadAsync());
        }

        // A host's action on the meeting; its answer is the meeting as it is now.
        private async Task<ServiceResult<MeetingDto>> HostAsync(Guid meetingId, Func<Scene, Task<string?>> act)
        {
            var (scene, problem) = await OpenAsync<MeetingDto>(meetingId);
            if (problem is not null)
                return problem;
            if (!scene!.Host)
                return ServiceResult<MeetingDto>.Fail(OnlyHosts, HttpStatusCode.Forbidden);
            if (scene.Meeting.Endedat is not null)
                return ServiceResult<MeetingDto>.Fail(Text.Of("meetings.ended"), HttpStatusCode.Conflict);
            if (await act(scene) is string notDone)
                return ServiceResult<MeetingDto>.Fail(notDone, HttpStatusCode.Conflict);
            return ServiceResult<MeetingDto>.Success(Dto(scene));
        }

        private MeetingDto Dto(Scene scene)
        {
            var (user, meeting, card, channel, people, sees, host) = scene;
            var problem = RefusalOf(meeting, user);
            var inNow = InNow(meeting.Id, people);
            var inside = inNow.Any(p => p.Id == user.Id);
            var door = doors.StateOf(meeting.Id, user.Id);
            return new MeetingDto
            {
                Id = meeting.Id,
                ChannelId = sees ? channel.Id : null,
                ChannelKind = sees ? channel.Kind.ToString() : null,
                ChannelName = !sees ? string.Empty
                    : channel.Kind == ChannelKind.Direct
                        ? people.DirectNameOf(memberRepository.Where(m => m.Channelid == channel.Id).Select(m => m.Userid).ToList(), user)
                        : channel.Name ?? string.Empty,
                StartedBy = people.Names.GetValueOrDefault(card.Actorid, Text.Of("notifications.someone")),
                StartedAt = card.Createdat,
                IsEnded = meeting.Endedat is not null,
                EndedAt = meeting.Endedat,
                People = inNow,
                CanJoin = problem is null,
                Problem = problem,
                IsHost = host,
                IsLocked = doors.IsLocked(meeting.Id),
                Hosts = HostsIn(meeting.Id, card, channel, people),
                Knocking = !host ? [] : doors.KnockingAt(meeting.Id)
                    .Select(id => new PersonOptionDto { Id = id, Name = people.Names.GetValueOrDefault(id, Text.Of("notifications.someone")) }).ToList(),
                Door = door is DoorState.Waiting or DoorState.TurnedAway ? door.ToString() : null,
                // The chat is the card's thread: whoever sees the conversation, and - while it is on - whoever is in it.
                Chat = sees || (inside && meeting.Endedat is null) ? new MeetingChatDto { ChannelId = channel.Id, ThreadId = card.Id } : null
            };
        }

        private List<PersonOptionDto> InNow(Guid meetingId, ChannelPeople people) =>
            participantRepository.Where(p => p.Meetingid == meetingId && p.Leftat == null).Select(p => p.Actorid).Distinct().ToList()
                .Select(id => new PersonOptionDto { Id = id, Name = people.Names.GetValueOrDefault(id, Text.Of("notifications.someone")) })
                .OrderBy(p => p.Name)
                .ToList();

        private bool IsInside(Guid meetingId, Guid userId) =>
            participantRepository.Where(p => p.Meetingid == meetingId && p.Actorid == userId && p.Leftat == null).Any();

        // The people in it now who run it.
        private List<Guid> HostsIn(Guid meetingId, ChannelMessage card, Channel channel, ChannelPeople people)
        {
            var inside = participantRepository.Where(p => p.Meetingid == meetingId && p.Leftat == null).Select(p => p.Actorid).Distinct().ToList();
            return people.Users.Where(u => inside.Contains(u.Id) && HostOf(card, channel, people, u)).Select(u => u.Id).ToList();
        }

        // Each person once: their comings and goings added up (a coming that has not gone counts until now).
        private List<MeetingAttendeeDto> AttendeesOf(Scene scene)
        {
            var now = DateTime.UtcNow;
            var meetingId = scene.Meeting.Id;
            return participantRepository.Where(p => p.Meetingid == meetingId).Select(p => new { p.Actorid, p.Joinedat, p.Leftat }).ToList()
                .GroupBy(p => p.Actorid)
                .Select(g => new MeetingAttendeeDto
                {
                    Id = g.Key,
                    Name = scene.People.Names.GetValueOrDefault(g.Key, Text.Of("notifications.someone")),
                    FirstJoined = g.Min(p => p.Joinedat),
                    IsIn = g.Any(p => p.Leftat == null),
                    LastLeft = g.Any(p => p.Leftat == null) ? null : g.Max(p => p.Leftat),
                    Minutes = (int)Math.Round(g.Sum(p => ((p.Leftat ?? now) - p.Joinedat).TotalMinutes)),
                    Joins = g.Count()
                })
                .OrderBy(a => a.FirstJoined)
                .ToList();
        }

        // The meetings' cards changed (someone came or went, it ended): their conversations' people hear it.
        private async Task TellAsync(List<Guid> meetingIds)
        {
            var cards = meetingRepository.Where(m => meetingIds.Contains(m.Id))
                .Select(m => new { MeetingId = m.Id, MessageId = m.Channelmessageid, m.Message!.Channelid, m.Message.Number })
                .ToList();
            if (cards.Count == 0)
                return;
            var people = await access.LoadAsync();
            foreach (var card in cards)
            {
                var channel = channelRepository.Where(c => c.Id == card.Channelid).First();
                realtime.Send(access.AudienceOf(channel, people), new(ChatNews.MeetingChanged,
                    new { channelId = card.Channelid, number = card.Number, id = card.MessageId, parentId = (Guid?)null, meetingId = card.MeetingId }));
            }
        }

        // The room changed: the people in it, the ones at its door, and these (a knocker answered, people let in).
        private void TellRoom(Guid meetingId, IEnumerable<Guid> also)
        {
            var inside = participantRepository.Where(p => p.Meetingid == meetingId && p.Leftat == null).Select(p => p.Actorid).Distinct().ToList();
            realtime.Send(inside.Concat(doors.KnockingAt(meetingId)).Concat(also).Distinct(), new(MeetingNews.Room, new { meetingId }));
        }
    }
}
