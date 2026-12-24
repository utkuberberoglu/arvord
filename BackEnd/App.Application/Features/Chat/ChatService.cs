using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Assistant;
using App.Application.Features.Files;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Meetings;
using App.Application.Features.Projects;
using App.Application.Features.Push;
using App.Application.Features.Realtime;
using App.Application.Features.Search;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Chat
{
    /// <summary>A channel as a row of the sidebar.</summary>
    public record ChatChannelItemDto
    {
        public Guid Id { get; set; }
        /// <summary>Public, Private, Direct or Assistant.</summary>
        public string Kind { get; set; } = string.Empty;
        /// <summary>A channel's name; a direct message's people without the caller ("Can Demir, Elif Kaya"; alone: "Ayşe Kaya (you)"); the assistant's name.</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>Messages by others in the main flow after the last one the caller read.</summary>
        public int Unread { get; set; }
        /// <summary>Of them, the ones that mention the caller.</summary>
        public int Mentions { get; set; }
        public bool IsArchived { get; set; }
        /// <summary>The caller muted it: not bold, no notifications (a message that mentions them still shows).</summary>
        public bool IsMuted { get; set; }
        /// <summary>A direct message with one other person: who (ChatDto.Online says whether they are online).</summary>
        public Guid? PersonId { get; set; }
        /// <summary>A direct message's latest message in the main flow (not removed): when, its start as people read it, and
        /// whether the caller wrote it. Null: nothing written yet.</summary>
        public DateTime? LastAt { get; set; }
        public string? LastText { get; set; }
        public bool LastIsMine { get; set; }
    }

    /// <summary>The menu's Chat badge: Count - unread direct messages and messages that mention the caller (muted ones:
    /// only what mentions them); HasUnread - anything unread in a conversation that is not muted (a dot when Count is 0).</summary>
    public record ChatBadgeDto
    {
        public int Count { get; set; }
        public bool HasUnread { get; set; }
    }

    /// <summary>
    /// What a browser notification says about a message (ChatNews.Notify): who wrote it where, and its text as people read
    /// it (mentions as names; only attachments: their names). OpenAt: the number the channel opens at (a reply: its
    /// thread's message's).
    /// </summary>
    public record ChatNoticeDto
    {
        public Guid ChannelId { get; set; }
        public string ChannelKind { get; set; } = string.Empty;
        /// <summary>A channel's name; a direct message's people without the caller.</summary>
        public string ChannelName { get; set; } = string.Empty;
        public string AuthorName { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public int Number { get; set; }
        public Guid? ParentId { get; set; }
        public int OpenAt { get; set; }
    }

    /// <summary>One emoji on a message: how many gave it, whether the caller did, and who (by name, the first first).</summary>
    public record ChatReactionDto
    {
        public string Emoji { get; set; } = string.Empty;
        public int Count { get; set; }
        public bool Mine { get; set; }
        public List<string> Names { get; set; } = new();
    }

    /// <summary>An attachment: an image is shown in the message, anything else is downloaded. Url: a short-lived link.</summary>
    public record ChatFileDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public bool IsImage { get; set; }
        /// <summary>In bytes.</summary>
        public long Size { get; set; }
    }

    /// <summary>A meeting's card: whether it is still on and who is in it now; once over, how long it was and how many came.</summary>
    public record ChatMeetingDto
    {
        public Guid Id { get; set; }
        public bool IsEnded { get; set; }
        /// <summary>The people in it now.</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>How many different people were in it.</summary>
        public int Attended { get; set; }
        /// <summary>Over: how long it was, in minutes.</summary>
        public int? Minutes { get; set; }
    }

    /// <summary>A meeting just started: it, and its card in the channel.</summary>
    public record ChatMeetingStartedDto
    {
        public Guid MeetingId { get; set; }
        public ChatMessageDto Message { get; set; } = new();
    }

    /// <summary>A message as the screen shows it; a removed one has no text, attachments, reactions or mentions.</summary>
    public record ChatMessageDto
    {
        public Guid Id { get; set; }
        public Guid ChannelId { get; set; }
        public int Number { get; set; }
        public Guid AuthorId { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        /// <summary>The text; a mention is in it as &lt;@person's Id&gt; (Mentions has their names).</summary>
        public string Body { get; set; } = string.Empty;
        public bool IsDeleted { get; set; }
        public bool IsEdited { get; set; }
        public DateTime CreatedAt { get; set; }
        /// <summary>The caller wrote it and it can still change (not removed, the caller may write in the channel: not archived, the assistant on).</summary>
        public bool CanEdit { get; set; }
        /// <summary>The message whose thread it is in (null: the channel's main flow).</summary>
        public Guid? ParentId { get; set; }
        /// <summary>A main-flow message's replies (removed ones not counted), and when the latest was written.</summary>
        public int ReplyCount { get; set; }
        public DateTime? LastReplyAt { get; set; }
        public bool IsPinned { get; set; }
        public List<ChatReactionDto> Reactions { get; set; } = new();
        public List<ChatFileDto> Files { get; set; } = new();
        /// <summary>The people its text mentions, with their current names.</summary>
        public List<PersonOptionDto> Mentions { get; set; } = new();
        /// <summary>A meeting's card (the message started it); its text is not edited.</summary>
        public ChatMeetingDto? Meeting { get; set; }
    }

    /// <summary>The channel the screen shows: what it is, what the caller may do in it, a page of its main flow (oldest first).</summary>
    public record ChatChannelDto
    {
        public Guid Id { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Topic { get; set; }
        public bool IsArchived { get; set; }
        /// <summary>In the caller's sidebar (a public channel they joined; a private one or a direct message they are in).</summary>
        public bool IsJoined { get; set; }
        public bool CanWrite { get; set; }
        /// <summary>
        /// Why nobody writes here now, the sentence the screen shows in place of the box (null: nothing stops it): the
        /// assistant is off - its conversation stays readable (user decision 2026-12-04).
        /// </summary>
        public string? Unavailable { get; set; }
        /// <summary>May rename it, set its topic, change a private one's people, archive it.</summary>
        public bool CanManage { get; set; }
        /// <summary>The caller muted it.</summary>
        public bool IsMuted { get; set; }
        /// <summary>May start a meeting in it (may write in it, and meetings run on this server).</summary>
        public bool CanMeet { get; set; }
        /// <summary>How many people are in it: a public channel's joined people, a private one's list, a direct message's people.</summary>
        public int MemberCount { get; set; }
        /// <summary>A direct message's people.</summary>
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>A private channel's list, for whoever runs it (to change it).</summary>
        public List<FlowAssigneeDto> List { get; set; } = new();
        /// <summary>The highest message number the caller has read.</summary>
        public int LastReadNumber { get; set; }
        public List<ChatMessageDto> Messages { get; set; } = new();
        /// <summary>There are older messages than the first one here.</summary>
        public bool HasOlder { get; set; }
        /// <summary>There are newer ones than the last one here (it was opened at a message, not at its latest).</summary>
        public bool HasNewer { get; set; }
    }

    /// <summary>
    /// The chat screen: the caller's channels and direct messages with what they have not read, and the channel asked for.
    /// Problem: why that channel is not shown (not found, or not the caller's to see).
    /// </summary>
    public record ChatDto
    {
        public Guid UserId { get; set; }
        /// <summary>The reactions offered (MessageText.Palette).</summary>
        public List<string> Reactions { get; set; } = [.. MessageText.Palette];
        /// <summary>Public channels joined and private ones the caller is in, by name.</summary>
        public List<ChatChannelItemDto> Channels { get; set; } = new();
        /// <summary>The caller's conversations (direct messages written in, and the one open), the latest written first.</summary>
        public List<ChatChannelItemDto> Directs { get; set; } = new();
        /// <summary>
        /// The caller's conversation with the assistant: listed whenever it exists, the assistant on or off (user decision
        /// 2026-12-04; off: read only, and Presence does not have it), and while the assistant is on before its first opening
        /// too - then Id is empty: POST api/Chat/Assistant opens it. Null: none yet and the assistant is off. PersonId: the
        /// assistant, for its picture and its dot.
        /// </summary>
        public ChatChannelItemDto? Assistant { get; set; }
        /// <summary>
        /// Everyone else in the organization the caller has no conversation of their own with yet, by name (Detail: their
        /// position); choosing one opens the conversation.
        /// </summary>
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>Unread messages that mention the caller, in all their conversations (the Mentions button's count).</summary>
        public int UnreadMentions { get; set; }
        /// <summary>
        /// Of the people the sidebar shows (direct messages' persons, People), the ones online now and how (Available, Busy,
        /// Away; PresenceStatus) - a person not here is offline; news "presence" changes it. The assistant is here as
        /// Available while it is on (news "assistant.switched" tells it went on or off).
        /// </summary>
        public Dictionary<Guid, string> Presence { get; set; } = new();
        public ChatChannelDto? Channel { get; set; }
        public string? Problem { get; set; }
    }

    /// <summary>
    /// A page of a channel's main flow, oldest first. HasOlder: (the latest, before, around) there are older ones than the
    /// first here. HasNewer: (around, after) there are newer ones than the last here.
    /// </summary>
    public record ChatMessagesDto
    {
        public Guid ChannelId { get; set; }
        public List<ChatMessageDto> Messages { get; set; } = new();
        public bool HasOlder { get; set; }
        public bool HasNewer { get; set; }
    }

    /// <summary>A message's thread: the message and a page of its replies (oldest first; paging as ChatMessagesDto).</summary>
    public record ChatThreadDto
    {
        public Guid ChannelId { get; set; }
        /// <summary>The channel's name as the sidebar shows it.</summary>
        public string ChannelName { get; set; } = string.Empty;
        public string ChannelKind { get; set; } = string.Empty;
        public ChatMessageDto Root { get; set; } = new();
        public List<ChatMessageDto> Replies { get; set; } = new();
        public bool HasOlder { get; set; }
        public bool HasNewer { get; set; }
        /// <summary>The caller may reply (they may write in the channel and the message is not removed).</summary>
        public bool CanWrite { get; set; }
    }

    /// <summary>A message found (searched for, or mentioning the caller) and where it is.</summary>
    public record ChatHitDto
    {
        public Guid ChannelId { get; set; }
        public string ChannelName { get; set; } = string.Empty;
        public string ChannelKind { get; set; } = string.Empty;
        /// <summary>The number the channel opens at: the message's own, or for a reply the number of its thread's message.</summary>
        public int OpenAt { get; set; }
        /// <summary>As the channel shows it; nothing on it is changed from a list of hits (CanEdit is false).</summary>
        public ChatMessageDto Message { get; set; } = new();
    }

    /// <summary>Messages found, the latest first. Unavailable: why searching does not work on this server (null: it does).</summary>
    public record ChatHitsDto
    {
        public string? Unavailable { get; set; }
        public List<ChatHitDto> Hits { get; set; } = new();
    }

    public record ChatBrowseChannelDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Topic { get; set; }
        public int MemberCount { get; set; }
        public bool IsJoined { get; set; }
        public bool IsArchived { get; set; }
    }

    /// <summary>Every public channel, to join one.</summary>
    public record ChatBrowseDto
    {
        public List<ChatBrowseChannelDto> Channels { get; set; } = new();
    }

    /// <summary>What the chat's pickers offer.</summary>
    public record ChatPickerDto
    {
        /// <summary>People to write to or mention (everyone in the organization but the caller).</summary>
        public List<FlowAssigneeDto> People { get; set; } = new();
        /// <summary>What a private channel's list may hold: people, positions, departments.</summary>
        public List<FlowAssigneeDto> Targets { get; set; } = new();
    }

    /// <summary>Kind: Public or Private; People: a private channel's list.</summary>
    public record CreateChannelRequest(string? Kind, string? Name, string? Topic, List<AssigneeRequest>? People);

    /// <summary>The people to write to (the caller is added); none: a note to oneself.</summary>
    public record OpenDirectRequest(List<Guid>? UserIds);

    /// <summary>What is null stays; People: a private channel's whole new list.</summary>
    public record SaveChannelRequest(string? Name, string? Topic, List<AssigneeRequest>? People);

    /// <summary>
    /// Body: the text (a mention as &lt;@person's Id&gt;); may be empty when files are attached. ParentId: a reply in that
    /// message's thread. FileIds: the writer's own uploads (POST api/Files?attachment=true), attached to no message yet.
    /// </summary>
    public record PostMessageRequest(string? Body, Guid? ParentId = null, List<Guid>? FileIds = null);

    public record EditMessageRequest(string? Body);

    /// <summary>One emoji: given, or taken back when the caller had given it.</summary>
    public record ReactRequest(string? Emoji);

    public record PinRequest(bool Pinned);

    public record MuteRequest(bool Muted);

    public record ReadChannelRequest(int Number);

    /// <summary>The chat's news (IRealtime): what changed and where - the screen fetches the rest.</summary>
    public static class ChatNews
    {
        /// <summary>{ channelId, number, id, parentId }: parentId is the thread's message for a reply (null: the main flow).</summary>
        public const string MessageAdded = "message.added";
        /// <summary>{ channelId, number, id, parentId }: edited, removed, reacted to, pinned or unpinned.</summary>
        public const string MessageChanged = "message.changed";
        /// <summary>{ channelId, number, id, parentId }: to the people a message mentions (when it is written, or an edit adds them).</summary>
        public const string Mentioned = "mentioned";
        /// <summary>
        /// { channelId, number, id, parentId }: a browser notification for the person - a direct message, a message that
        /// mentions them, a reply in a thread they started or replied in; never for a conversation they muted.
        /// </summary>
        public const string Notify = "notify";
        /// <summary>{ channelId, number, id, parentId, meetingId }: a meeting's card changed - someone came or went, it ended.</summary>
        public const string MeetingChanged = "meeting.changed";
        /// <summary>{ channelId }: opened, renamed, archived, its people changed.</summary>
        public const string ChannelChanged = "channel.changed";
        /// <summary>{ channelId }: the person's own state in it changed - read, muted (their other screens update).</summary>
        public const string ChannelRead = "channel.read";
        /// <summary>{ channelId, userId, name }</summary>
        public const string Typing = "typing";
        /// <summary>
        /// { channelId, parentId, text }: the assistant's answer so far, to the person it is for. The one news that carries
        /// content: it is not saved yet, so there is nothing to fetch; message.added follows with the finished message.
        /// </summary>
        public const string AssistantText = "assistant.text";
    }

    public interface IChatService
    {
        /// <summary>around: the channel opens at that message number (a hit) instead of at its latest messages.</summary>
        Task<ServiceResult<ChatDto>> GetAsync(Guid? channelId, int? around);
        /// <summary>The main flow: older than before, the ones written after a number (catching up), or the ones around one.</summary>
        Task<ServiceResult<ChatMessagesDto>> GetMessagesAsync(Guid channelId, int? before, int? after, int? around);
        Task<ServiceResult<ChatMessageDto>> GetMessageAsync(Guid messageId);
        /// <summary>What a browser notification says about the message.</summary>
        Task<ServiceResult<ChatNoticeDto>> GetNoticeAsync(Guid messageId);
        /// <summary>The menu's Chat badge.</summary>
        Task<ServiceResult<ChatBadgeDto>> BadgeAsync();
        /// <summary>The thread the message is in, or under; its replies are paged like the main flow.</summary>
        Task<ServiceResult<ChatThreadDto>> GetThreadAsync(Guid messageId, int? before, int? after);
        /// <summary>The channel's pinned messages, the latest pinned first (a pinned reply opens at its thread's message).</summary>
        Task<ServiceResult<ChatHitsDto>> GetPinnedAsync(Guid channelId);
        /// <summary>Messages that mention the caller, in the channels they see, the latest first.</summary>
        Task<ServiceResult<ChatHitsDto>> MentionsAsync();
        /// <summary>Messages with every word, in the channels the caller sees, the latest first.</summary>
        Task<ServiceResult<ChatHitsDto>> SearchAsync(string? q);
        Task<ServiceResult<ChatBrowseDto>> BrowseAsync();
        Task<ServiceResult<ChatPickerDto>> PickerAsync();
        Task<ServiceResult<ChatDto>> CreateChannelAsync(CreateChannelRequest request);
        Task<ServiceResult<ChatDto>> OpenDirectAsync(OpenDirectRequest request);
        /// <summary>The caller's conversation with the assistant: the one there is (on or off), or a new one (only while it is on).</summary>
        Task<ServiceResult<ChatDto>> OpenAssistantAsync();
        /// <summary>The assistant's answer: written, and told to the person it is for (no caller: it comes from the background).</summary>
        Task<ChatProblem?> PostAnswerAsync(Guid channelId, Guid? parentId, string text);
        Task<ServiceResult<ChatDto>> SaveChannelAsync(Guid channelId, SaveChannelRequest request);
        Task<ServiceResult<ChatDto>> ArchiveAsync(Guid channelId);
        Task<ServiceResult<ChatDto>> JoinAsync(Guid channelId);
        Task<ServiceResult<ChatDto>> LeaveAsync(Guid channelId);
        Task<ServiceResult<ChatMessageDto>> PostAsync(Guid channelId, PostMessageRequest request);
        /// <summary>A meeting in the channel: its card goes in like a message.</summary>
        Task<ServiceResult<ChatMeetingStartedDto>> StartMeetingAsync(Guid channelId);
        Task<ServiceResult<ChatMessageDto>> EditAsync(Guid messageId, EditMessageRequest request);
        Task<ServiceResult<ChatMessageDto>> DeleteMessageAsync(Guid messageId);
        Task<ServiceResult<ChatMessageDto>> ReactAsync(Guid messageId, ReactRequest request);
        Task<ServiceResult<ChatMessageDto>> PinAsync(Guid messageId, PinRequest request);
        Task<ServiceResult<ChatChannelItemDto>> ReadAsync(Guid channelId, ReadChannelRequest request);
        /// <summary>A conversation in the caller's sidebar, muted or unmuted.</summary>
        Task<ServiceResult<ChatDto>> MuteAsync(Guid channelId, MuteRequest request);
        Task<ServiceResult> TypingAsync(Guid channelId);
    }

    /// <summary>
    /// The chat screen (user decision 2026-10-15; README "To do" 21): the sidebar, a channel and its messages, threads,
    /// pinned messages, mentions, search, muting, and every change asked from it; the menu's Chat badge and what a browser
    /// notification says. Who may do what is ChannelAccess's, the writing ChannelBook's; this assembles what the screen
    /// shows and, after each change, tells the people concerned (IRealtime) - only that something changed - and alerts the
    /// ones a new message is for (ChatNews.Notify).
    /// </summary>
    public class ChatService(
        IChannelAccess access,
        IChannelBook book,
        IRealtime realtime,
        IPush push,
        IPresence presence,
        IMessageSearch search,
        IFileLinks fileLinks,
        IGenericRepository<Channel> channelRepository,
        IGenericRepository<ChannelMember> memberRepository,
        IGenericRepository<ChannelMessage> messageRepository,
        IGenericRepository<ChannelMessageVersion> versionRepository,
        IGenericRepository<ChannelMessageReaction> reactionRepository,
        IGenericRepository<ChannelMessageFile> messageFileRepository,
        IGenericRepository<ChannelMessageMention> mentionRepository,
        IMeetingBook meetings,
        IMediaServer media,
        IGenericRepository<Meeting> meetingRepository,
        IGenericRepository<MeetingParticipant> participantRepository,
        IAssistantService assistant) : IChatService
    {
        // What the assistant's conversation says at its top.
        private static string AssistantTopic => Text.Of("chat.assistantTopic");
        private const int PageSize = 50;
        // Opening a channel at a message: this many before it and after it.
        private const int AroundSize = 25;
        // Catching up after a lost connection: at most this many at once (HasNewer: the screen asks again from the last one).
        private const int CatchUpSize = 500;
        private const int PinnedSize = 100;
        private const int HitsSize = 50;
        // A notification shows the start of the text (the browser cuts it shorter where it must).
        private const int NoticeLength = 200;
        // A direct message's latest message in the sidebar, in characters.
        private const int PreviewLength = 80;
        private static string ChooseWho => Text.Of("common.signIn");
        private static string NotVisible => Text.Of("chat.notVisible");
        private static string MessageNotFound => Text.Of("chat.messageNotFound");
        private static string OnlyItsPeople => Text.Of("chat.onlyItsPeople");
        private static string CannotWrite => Text.Of("chat.cannotWrite");

        public async Task<ServiceResult<ChatDto>> GetAsync(Guid? channelId, int? around)
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            return ServiceResult<ChatDto>.Success(Build(user, await access.LoadAsync(), channelId, around));
        }

        public async Task<ServiceResult<ChatMessagesDto>> GetMessagesAsync(Guid channelId, int? before, int? after, int? around)
        {
            var (user, people, _, rights, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatMessagesDto>(problem);
            var (rows, hasOlder, hasNewer) = Page(MainFlow(channelId), before, after, around);
            return ServiceResult<ChatMessagesDto>.Success(new ChatMessagesDto
            {
                ChannelId = channelId,
                Messages = MessagesOf(rows, user!, people!, rights.CanWrite),
                HasOlder = hasOlder,
                HasNewer = hasNewer
            });
        }

        public async Task<ServiceResult<ChatMessageDto>> GetMessageAsync(Guid messageId)
        {
            var message = messageRepository.Where(m => m.Id == messageId).FirstOrDefault();
            if (message is null)
                return ServiceResult<ChatMessageDto>.Fail(MessageNotFound, HttpStatusCode.NotFound);
            var (user, people, _, rights, problem) = await OpenAsync(message.Channelid);
            if (problem is not null)
                return Fail<ChatMessageDto>(problem);
            return ServiceResult<ChatMessageDto>.Success(MessagesOf([message], user!, people!, rights.CanWrite)[0]);
        }

        public async Task<ServiceResult<ChatNoticeDto>> GetNoticeAsync(Guid messageId)
        {
            var message = messageRepository.Where(m => m.Id == messageId).FirstOrDefault();
            if (message is null || message.Isdeleted)
                return ServiceResult<ChatNoticeDto>.Fail(MessageNotFound, HttpStatusCode.NotFound);
            var (user, people, channel, _, problem) = await OpenAsync(message.Channelid);
            if (problem is not null)
                return Fail<ChatNoticeDto>(problem);
            var text = MessageText.PlainOf(message.Body, people!.Names).Trim();
            if (text.Length == 0)
                text = "📎 " + string.Join(", ", messageFileRepository.Where(f => f.Channelmessageid == messageId).Select(f => f.File!.Filename).ToList());
            if (text.Length > NoticeLength)
                text = text[..(NoticeLength - 1)] + "…";
            return ServiceResult<ChatNoticeDto>.Success(new ChatNoticeDto
            {
                ChannelId = channel!.Id,
                ChannelKind = channel.Kind.ToString(),
                ChannelName = NameOf(channel, user!, people),
                AuthorName = people.Names.GetValueOrDefault(message.Actorid, Text.Of("notifications.someone")),
                Text = text,
                Number = message.Number,
                ParentId = message.Parentmessageid,
                OpenAt = message.Parentmessageid is Guid root
                    ? messageRepository.Where(m => m.Id == root).Select(m => m.Number).First()
                    : message.Number
            });
        }

        public async Task<ServiceResult<ChatBadgeDto>> BadgeAsync()
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatBadgeDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var (mine, rows) = SidebarOf(user, await access.LoadAsync());
            var unread = UnreadOf(mine.Select(c => c.Id).ToList(), user.Id);
            var badge = new ChatBadgeDto();
            foreach (var channel in mine)
            {
                var counts = unread.GetValueOrDefault(channel.Id);
                var muted = rows.GetValueOrDefault(channel.Id)?.Mutedat is not null;
                // A direct message counts what is not read; a channel, what mentions them; muted, only what mentions them.
                badge.Count += IsOneToOne(channel) && !muted ? counts.Count : counts.Mentions;
                badge.HasUnread |= !muted && counts.Count > 0;
            }
            return ServiceResult<ChatBadgeDto>.Success(badge);
        }

        public async Task<ServiceResult<ChatThreadDto>> GetThreadAsync(Guid messageId, int? before, int? after)
        {
            var asked = messageRepository.Where(m => m.Id == messageId).Select(m => new { m.Channelid, m.Parentmessageid }).FirstOrDefault();
            if (asked is null)
                return ServiceResult<ChatThreadDto>.Fail(MessageNotFound, HttpStatusCode.NotFound);
            var (user, people, channel, rights, problem) = await OpenThreadAsync(asked.Channelid, asked.Parentmessageid ?? messageId);
            if (problem is not null)
                return Fail<ChatThreadDto>(problem);
            var rootId = asked.Parentmessageid ?? messageId;
            var root = messageRepository.Where(m => m.Id == rootId).First();
            var (rows, hasOlder, hasNewer) = Page(messageRepository.Where(m => m.Parentmessageid == rootId), before, after, null);
            var shown = MessagesOf([root, .. rows], user!, people!, rights.CanWrite);
            return ServiceResult<ChatThreadDto>.Success(new ChatThreadDto
            {
                ChannelId = channel!.Id,
                ChannelName = NameOf(channel, user!, people!),
                ChannelKind = channel.Kind.ToString(),
                Root = shown[0],
                Replies = shown.Skip(1).ToList(),
                HasOlder = hasOlder,
                HasNewer = hasNewer,
                CanWrite = rights.CanWrite && !root.Isdeleted
            });
        }

        public async Task<ServiceResult<ChatHitsDto>> GetPinnedAsync(Guid channelId)
        {
            var (user, people, channel, _, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatHitsDto>(problem);
            var rows = messageRepository.Where(m => m.Channelid == channelId && m.Pinnedat != null && !m.Isdeleted)
                .OrderByDescending(m => m.Pinnedat).ThenByDescending(m => m.Number).Take(PinnedSize).ToList();
            return ServiceResult<ChatHitsDto>.Success(new ChatHitsDto
            {
                Hits = HitsOf(rows, new Dictionary<Guid, Channel> { [channelId] = channel! }, user!, people!)
            });
        }

        public async Task<ServiceResult<ChatHitsDto>> MentionsAsync()
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatHitsDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var people = await access.LoadAsync();
            var visible = VisibleTo(user, people);
            var ids = visible.Keys.ToList();
            var userId = user.Id;
            var rows = (from n in mentionRepository.Where(n => n.Userid == userId)
                        join m in messageRepository.Where(m => !m.Isdeleted && m.Actorid != userId && ids.Contains(m.Channelid))
                            on n.Channelmessageid equals m.Id
                        orderby m.Createdat descending, m.Number descending
                        select m).Take(HitsSize).ToList();
            return ServiceResult<ChatHitsDto>.Success(new ChatHitsDto { Hits = HitsOf(rows, visible, user, people) });
        }

        public async Task<ServiceResult<ChatHitsDto>> SearchAsync(string? q)
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatHitsDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            if (await search.UnavailableReasonAsync() is string reason)
                return ServiceResult<ChatHitsDto>.Success(new ChatHitsDto { Unavailable = reason });
            var words = SearchService.Words(q ?? string.Empty);
            if (words.Count == 0)
                return ServiceResult<ChatHitsDto>.Success(new ChatHitsDto());
            var people = await access.LoadAsync();
            var visible = VisibleTo(user, people);
            var found = await search.FindAsync(words, visible.Keys.ToList(), HitsSize);
            List<ChannelMessage> rows = found.Count == 0 ? [] : messageRepository.Where(m => found.Contains(m.Id)).ToList();
            var order = found.Select((id, at) => (id, at)).ToDictionary(x => x.id, x => x.at);
            return ServiceResult<ChatHitsDto>.Success(new ChatHitsDto
            {
                Hits = HitsOf(rows.OrderBy(m => order[m.Id]).ToList(), visible, user, people)
            });
        }

        public async Task<ServiceResult<ChatBrowseDto>> BrowseAsync()
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatBrowseDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var channels = channelRepository.Where(c => c.Kind == ChannelKind.Public).OrderBy(c => c.Name).ToList();
            var ids = channels.Select(c => c.Id).ToList();
            var counts = memberRepository.Where(m => ids.Contains(m.Channelid))
                .GroupBy(m => m.Channelid).Select(g => new { ChannelId = g.Key, Count = g.Count() })
                .ToDictionary(c => c.ChannelId, c => c.Count);
            var userId = user.Id;
            var joined = memberRepository.Where(m => m.Userid == userId && ids.Contains(m.Channelid)).Select(m => m.Channelid).ToHashSet();
            return ServiceResult<ChatBrowseDto>.Success(new ChatBrowseDto
            {
                Channels = channels.Select(c => new ChatBrowseChannelDto
                {
                    Id = c.Id,
                    Name = c.Name ?? string.Empty,
                    Topic = c.Topic,
                    MemberCount = counts.GetValueOrDefault(c.Id),
                    IsJoined = joined.Contains(c.Id),
                    IsArchived = c.Archivedat is not null
                }).ToList()
            });
        }

        public async Task<ServiceResult<ChatPickerDto>> PickerAsync()
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatPickerDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var people = await access.LoadAsync();
            var others = people.Users.Where(u => u.Id != user.Id).ToList();
            return ServiceResult<ChatPickerDto>.Success(new ChatPickerDto
            {
                People = people.Organization.Choices(others, [], [], ["User"]),
                Targets = people.Organization.Choices(people.Users, people.Positions, people.Departments, AssigneeTypes.People)
            });
        }

        public async Task<ServiceResult<ChatDto>> CreateChannelAsync(CreateChannelRequest request)
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            ChannelKind? kind = request.Kind?.Trim().ToLowerInvariant() switch
            {
                "public" => ChannelKind.Public,
                "private" => ChannelKind.Private,
                _ => null
            };
            if (kind is null)
                return ServiceResult<ChatDto>.Fail(Text.Of("chat.publicOrPrivate"));
            var (channel, problem) = await book.CreateAsync(kind.Value, request.Name, request.Topic, request.People, user, await access.LoadAsync());
            if (problem is not null)
                return Fail<ChatDto>(problem);
            var people = await access.LoadAsync(); // the new private list is in it now
            realtime.Send(access.AudienceOf(channel!, people), new(ChatNews.ChannelChanged, new { channelId = channel!.Id }));
            return ServiceResult<ChatDto>.Success(Build(user, people, channel.Id, null));
        }

        public async Task<ServiceResult<ChatDto>> OpenDirectAsync(OpenDirectRequest request)
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var (channel, problem) = await book.OpenDirectAsync(request.UserIds ?? [], user);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            var people = await access.LoadAsync();
            realtime.Send(access.AudienceOf(channel!, people), new(ChatNews.ChannelChanged, new { channelId = channel!.Id }));
            return ServiceResult<ChatDto>.Success(Build(user, people, channel.Id, null));
        }

        public async Task<ServiceResult<ChatDto>> OpenAssistantAsync()
        {
            var user = await access.CallerAsync();
            if (user is null)
                return ServiceResult<ChatDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var people = await access.LoadAsync();
            if (!people.AssistantIsOn)
            {
                // Off (user decision 2026-12-04): the conversation there is - the sidebar's - opens to be read; a new one
                // waits until it is on.
                var (mine, _) = SidebarOf(user, people);
                return mine.FirstOrDefault(c => c.Kind == ChannelKind.Assistant) is { } existing
                    ? ServiceResult<ChatDto>.Success(Build(user, people, existing.Id, null))
                    : ServiceResult<ChatDto>.Fail(AssistantService.Unreachable(people.AssistantName, people.IsAdmin(user)), HttpStatusCode.Conflict);
            }
            var (channel, problem) = await book.OpenAssistantAsync(user);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            realtime.Send([user.Id], new(ChatNews.ChannelChanged, new { channelId = channel!.Id }));
            return ServiceResult<ChatDto>.Success(Build(user, people, channel.Id, null));
        }

        public async Task<ChatProblem?> PostAnswerAsync(Guid channelId, Guid? parentId, string text)
        {
            var people = await access.LoadAsync();
            var (message, problem) = await book.PostAnswerAsync(channelId, text, parentId, people);
            if (problem is not null)
                return problem;
            Announce(channelRepository.Where(c => c.Id == channelId).First(), message!, Actor.AssistantId, people);
            return null;
        }

        public async Task<ServiceResult<ChatDto>> SaveChannelAsync(Guid channelId, SaveChannelRequest request)
        {
            var (user, people, channel, rights, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            if (!rights.CanManage)
                return ServiceResult<ChatDto>.Fail(OnlyItsPeople, HttpStatusCode.Forbidden);
            var before = access.AudienceOf(channel!, people!); // a private channel's people taken out hear it too
            var saved = await book.SaveAsync(channelId, request.Name, request.Topic, request.People, people!);
            if (saved is not null)
                return Fail<ChatDto>(saved);
            var after = await access.LoadAsync();
            var changed = channelRepository.Where(c => c.Id == channelId).First();
            realtime.Send(before.Union(access.AudienceOf(changed, after)), new(ChatNews.ChannelChanged, new { channelId }));
            return ServiceResult<ChatDto>.Success(Build(user!, after, channelId, null));
        }

        public async Task<ServiceResult<ChatDto>> ArchiveAsync(Guid channelId)
        {
            var (user, people, channel, rights, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            if (!rights.CanManage)
                return ServiceResult<ChatDto>.Fail(OnlyItsPeople, HttpStatusCode.Forbidden);
            if (await book.ArchiveAsync(channelId) is { } archived)
                return Fail<ChatDto>(archived);
            realtime.Send(access.AudienceOf(channel!, people!), new(ChatNews.ChannelChanged, new { channelId }));
            return ServiceResult<ChatDto>.Success(Build(user!, people!, channelId, null));
        }

        public async Task<ServiceResult<ChatDto>> JoinAsync(Guid channelId)
        {
            var (user, people, _, _, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            if (await book.JoinAsync(channelId, user!) is { } joined)
                return Fail<ChatDto>(joined);
            realtime.Send([user!.Id], new(ChatNews.ChannelChanged, new { channelId }));
            return ServiceResult<ChatDto>.Success(Build(user, people!, channelId, null));
        }

        public async Task<ServiceResult<ChatDto>> LeaveAsync(Guid channelId)
        {
            var (user, people, _, _, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            if (await book.LeaveAsync(channelId, user!) is { } left)
                return Fail<ChatDto>(left);
            realtime.Send([user!.Id], new(ChatNews.ChannelChanged, new { channelId }));
            return ServiceResult<ChatDto>.Success(Build(user, people!, channelId, null));
        }

        public async Task<ServiceResult<ChatMessageDto>> PostAsync(Guid channelId, PostMessageRequest request)
        {
            var root = request.ParentId is Guid parent
                ? messageRepository.Where(m => m.Id == parent).Select(m => m.Parentmessageid ?? m.Id).FirstOrDefault()
                : (Guid?)null;
            var (user, people, channel, rights, problem) = root is Guid thread ? await OpenThreadAsync(channelId, thread) : await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatMessageDto>(problem);
            if (!rights.CanWrite)
                return Fail<ChatMessageDto>(CannotWriteIn(channel!, user!, people!));
            var (message, posted) = await book.PostAsync(channelId, request.Body, request.ParentId, request.FileIds, user!, people!);
            if (posted is not null)
                return Fail<ChatMessageDto>(posted);
            Announce(channel!, message!, user!.Id, people!);
            if (channel!.Kind == ChannelKind.Assistant)
                await assistant.AskAsync(channelId, user.Id, message!.Parentmessageid, MessageText.PlainOf(message.Body, people!.Names));
            return ServiceResult<ChatMessageDto>.Success(MessagesOf([message!], user!, people!, true)[0]);
        }

        public async Task<ServiceResult<ChatMeetingStartedDto>> StartMeetingAsync(Guid channelId)
        {
            var (user, people, channel, rights, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatMeetingStartedDto>(problem);
            if (!rights.CanWrite)
                return Fail<ChatMeetingStartedDto>(CannotWriteIn(channel!, user!, people!));
            if (channel!.Kind == ChannelKind.Assistant)
                return ServiceResult<ChatMeetingStartedDto>.Fail(Text.Of("chat.assistantNotInMeetings"));
            if (!media.IsRunning)
                return ServiceResult<ChatMeetingStartedDto>.Fail(Text.Of("meetings.notAvailable"), HttpStatusCode.Conflict);
            var (meeting, card, started) = await meetings.StartAsync(channelId, user!, people!);
            if (started is not null)
                return Fail<ChatMeetingStartedDto>(started);
            Announce(channel!, card!, user!.Id, people!);
            return ServiceResult<ChatMeetingStartedDto>.Success(new ChatMeetingStartedDto
            {
                MeetingId = meeting!.Id,
                Message = MessagesOf([card!], user!, people!, true)[0]
            });
        }

        // A new message's news: to the conversation's people (writing in a public channel joins it, so the writer is among
        // them now), to the people it mentions, and a notification for the ones it is for - the people of a direct
        // message, the ones it mentions, a thread's people.
        private void Announce(Channel channel, ChannelMessage message, Guid writerId, ChannelPeople people)
        {
            var audience = access.AudienceOf(channel, people);
            Tell(ChatNews.MessageAdded, message, audience.Append(writerId).Concat(InMeetingOf(message.Parentmessageid)));
            var mentioned = MessageText.MentionsOf(message.Body);
            TellMentioned(channel, message, mentioned, writerId, people);
            var about = new List<Guid>(mentioned);
            if (IsOneToOne(channel))
                about.AddRange(audience);
            if (message.Parentmessageid is Guid root)
                about.AddRange(messageRepository.Where(m => (m.Id == root || m.Parentmessageid == root) && !m.Isdeleted)
                    .Select(m => m.Actorid).Distinct().ToList());
            Alert(channel, message, about, writerId, people);
        }

        // A conversation with fixed people, where every message is for them: a direct message, or one with the assistant.
        private static bool IsOneToOne(Channel channel) => channel.Kind is ChannelKind.Direct or ChannelKind.Assistant;

        // Why the caller may not write where they asked: the assistant's conversation while it is off says so in the words
        // the screen shows in place of the box (never a silent drop); anything else is CannotWrite.
        private static ChatProblem CannotWriteIn(Channel channel, User user, ChannelPeople people) =>
            people.UnavailableOf(channel, user) is string why ? new(why, HttpStatusCode.Conflict) : new(CannotWrite, HttpStatusCode.Forbidden);

        public Task<ServiceResult<ChatMessageDto>> EditAsync(Guid messageId, EditMessageRequest request) =>
            ChangeAsync(messageId, (user, people) => book.EditAsync(messageId, request.Body, user, people), inMeeting: true);

        public Task<ServiceResult<ChatMessageDto>> DeleteMessageAsync(Guid messageId) =>
            ChangeAsync(messageId, (user, _) => book.DeleteAsync(messageId, user), inMeeting: true);

        public Task<ServiceResult<ChatMessageDto>> ReactAsync(Guid messageId, ReactRequest request) =>
            ChangeAsync(messageId, (user, _) => book.ReactAsync(messageId, request.Emoji, user), inMeeting: true);

        // Pinning changes the conversation's own list: only its people.
        public Task<ServiceResult<ChatMessageDto>> PinAsync(Guid messageId, PinRequest request) =>
            ChangeAsync(messageId, (_, _) => book.PinAsync(messageId, request.Pinned), inMeeting: false);

        // A change to a message: the caller must be able to write in its channel (inMeeting: or, in a meeting's thread, be
        // in the meeting). An edit that mentions someone new tells them.
        private async Task<ServiceResult<ChatMessageDto>> ChangeAsync(Guid messageId,
            Func<User, ChannelPeople, Task<(ChannelMessage? Message, ChatProblem? Problem)>> change, bool inMeeting)
        {
            var before = messageRepository.Where(m => m.Id == messageId).Select(m => new { m.Channelid, m.Body, m.Parentmessageid }).FirstOrDefault();
            if (before is null)
                return ServiceResult<ChatMessageDto>.Fail(MessageNotFound, HttpStatusCode.NotFound);
            var (user, people, channel, rights, problem) = inMeeting
                ? await OpenThreadAsync(before.Channelid, before.Parentmessageid ?? messageId)
                : await OpenAsync(before.Channelid);
            if (problem is not null)
                return Fail<ChatMessageDto>(problem);
            if (!rights.CanWrite)
                return Fail<ChatMessageDto>(CannotWriteIn(channel!, user!, people!));
            var (message, changed) = await change(user!, people!);
            if (changed is not null)
                return Fail<ChatMessageDto>(changed);
            Tell(ChatNews.MessageChanged, message!, access.AudienceOf(channel!, people!).Append(user!.Id).Concat(InMeetingOf(message!.Parentmessageid ?? message.Id)));
            var mentioned = MessageText.MentionsOf(message!.Body).Except(MessageText.MentionsOf(before.Body)).ToList();
            TellMentioned(channel!, message!, mentioned, user.Id, people!);
            Alert(channel!, message!, mentioned, user.Id, people!);
            return ServiceResult<ChatMessageDto>.Success(MessagesOf([message!], user, people!, true)[0]);
        }

        public async Task<ServiceResult<ChatChannelItemDto>> ReadAsync(Guid channelId, ReadChannelRequest request)
        {
            var (user, people, channel, _, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatChannelItemDto>(problem);
            if (await book.ReadAsync(channelId, request.Number, user!) is { } read)
                return Fail<ChatChannelItemDto>(read);
            realtime.Send([user!.Id], new(ChatNews.ChannelRead, new { channelId }));
            // Read here: the person's phones take the conversation's notifications away.
            push.Tell([user.Id], PushNotes.ReadChannel(channelId));
            var partners = channel!.Kind == ChannelKind.Direct ? PartnersOf(MembersOf([channelId]), user.Id) : new Dictionary<Guid, Guid>();
            var personId = channel.Kind == ChannelKind.Assistant ? Actor.AssistantId : partners.TryGetValue(channelId, out var partner) ? partner : (Guid?)null;
            return ServiceResult<ChatChannelItemDto>.Success(Item(channel, NameOf(channel, user, people!), UnreadOf([channelId], user.Id),
                access.MemberOf(channelId, user.Id), personId));
        }

        public async Task<ServiceResult<ChatDto>> MuteAsync(Guid channelId, MuteRequest request)
        {
            var (user, people, _, rights, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return Fail<ChatDto>(problem);
            if (!rights.IsJoined)
                return ServiceResult<ChatDto>.Fail(Text.Of("chat.onlySidebarMuted"));
            if (await book.MuteAsync(channelId, request.Muted, user!) is { } muted)
                return Fail<ChatDto>(muted);
            realtime.Send([user!.Id], new(ChatNews.ChannelRead, new { channelId }));
            return ServiceResult<ChatDto>.Success(Build(user, people!, channelId, null));
        }

        public async Task<ServiceResult> TypingAsync(Guid channelId)
        {
            var (user, people, channel, rights, problem) = await OpenAsync(channelId);
            if (problem is not null)
                return ServiceResult.Fail(problem.Message, problem.Status);
            if (!rights.CanWrite)
            {
                var refused = CannotWriteIn(channel!, user!, people!);
                return ServiceResult.Fail(refused.Message, refused.Status);
            }
            realtime.Send(access.AudienceOf(channel!, people!).Where(id => id != user!.Id),
                new(ChatNews.Typing, new { channelId, userId = user!.Id, name = PersonName.Of(user) }));
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }

        // The caller, the organization, the channel and what the caller may do in it - or why not.
        private async Task<(User? User, ChannelPeople? People, Channel? Channel, ChannelRights Rights, ChatProblem? Problem)> OpenAsync(Guid channelId)
        {
            var user = await access.CallerAsync();
            if (user is null)
                return (null, null, null, ChannelRights.None, new(ChooseWho, HttpStatusCode.Forbidden));
            var people = await access.LoadAsync();
            var channel = channelRepository.Where(c => c.Id == channelId).FirstOrDefault();
            var rights = channel is null ? ChannelRights.None : people.RightsOf(channel, user, access.MemberOf(channelId, user.Id));
            if (channel is null || !rights.CanSee)
                return (user, people, null, ChannelRights.None, new(NotVisible, HttpStatusCode.NotFound));
            return (user, people, channel, rights, null);
        }

        // A thread of the channel. A meeting's chat is its card's thread (user decision 2026-10-27): whoever is in the
        // meeting now may read it and write in it like the conversation's people, even when the conversation is not theirs
        // to see (they came by the meeting's link) - the one exception to ChannelAccess, for that thread only.
        private async Task<(User? User, ChannelPeople? People, Channel? Channel, ChannelRights Rights, ChatProblem? Problem)> OpenThreadAsync(Guid channelId, Guid rootId)
        {
            var opened = await OpenAsync(channelId);
            if (opened.User is null || (opened.Problem is null && opened.Rights.CanWrite))
                return opened;
            var meetingId = meetingRepository.Where(m => m.Channelmessageid == rootId && m.Endedat == null).Select(m => (Guid?)m.Id).FirstOrDefault();
            var userId = opened.User.Id;
            if (meetingId is not Guid meeting || !participantRepository.Where(p => p.Meetingid == meeting && p.Actorid == userId && p.Leftat == null).Any())
                return opened;
            var channel = channelRepository.Where(c => c.Id == channelId).First();
            return (opened.User, opened.People, channel, new ChannelRights(true, channel.Archivedat is null, false, opened.Rights.IsJoined), null);
        }

        // The people in the meeting whose card is this thread's message (none: it is not a meeting's), to hear about its replies.
        private List<Guid> InMeetingOf(Guid? rootId) => rootId is not Guid root ? []
            : participantRepository.Where(p => p.Leftat == null && p.Meeting!.Channelmessageid == root && p.Meeting.Endedat == null)
                .Select(p => p.Actorid).Distinct().ToList();

        // Every channel the caller may see: the public ones, the private ones their list reaches, the direct messages they are in.
        private Dictionary<Guid, Channel> VisibleTo(User user, ChannelPeople people)
        {
            var userId = user.Id;
            var rows = memberRepository.Where(m => m.Userid == userId).ToDictionary(m => m.Channelid);
            var ids = rows.Keys.ToList();
            return channelRepository.Where(c => c.Kind == ChannelKind.Public || c.Kind == ChannelKind.Private || ids.Contains(c.Id)).ToList()
                .Where(c => people.RightsOf(c, user, rows.GetValueOrDefault(c.Id)).CanSee)
                .ToDictionary(c => c.Id);
        }

        // A message's news, to these people: which channel, which message, in which thread.
        private void Tell(string type, ChannelMessage message, IEnumerable<Guid> userIds) =>
            realtime.Send(userIds.Distinct(), new(type, new { channelId = message.Channelid, number = message.Number, id = message.Id, parentId = message.Parentmessageid }));

        // The people a message mentions who can see it (the others would not find it), but not its writer.
        private void TellMentioned(Channel channel, ChannelMessage message, IEnumerable<Guid> mentioned, Guid writerId, ChannelPeople people)
        {
            var told = mentioned.Where(id => id != writerId).ToHashSet();
            if (channel.Kind != ChannelKind.Public)
                told.IntersectWith(access.AudienceOf(channel, people));
            if (told.Count > 0)
                Tell(ChatNews.Mentioned, message, told);
        }

        // A browser notification (ChatNews.Notify) for the people a new message is about - those who can see it, never its
        // writer, nor whoever muted the conversation.
        private void Alert(Channel channel, ChannelMessage message, IEnumerable<Guid> about, Guid writerId, ChannelPeople people)
        {
            var alerted = about.ToHashSet();
            alerted.Remove(writerId);
            if (alerted.Count == 0)
                return;
            if (channel.Kind != ChannelKind.Public)
                alerted.IntersectWith(access.AudienceOf(channel, people));
            var channelId = channel.Id;
            alerted.ExceptWith(memberRepository.Where(m => m.Channelid == channelId && m.Mutedat != null).Select(m => m.Userid).ToList());
            if (alerted.Count == 0)
                return;
            Tell(ChatNews.Notify, message, alerted);
            push.Tell(alerted, PushNotes.NewMessage(channelId, message.Id));
        }

        private ChatDto Build(User user, ChannelPeople people, Guid? channelId, int? around)
        {
            var dto = new ChatDto { UserId = user.Id };
            FillSidebar(dto, user, people, channelId);
            if (channelId is not Guid id)
                return dto;
            var channel = channelRepository.Where(c => c.Id == id).FirstOrDefault();
            var member = channel is null ? null : access.MemberOf(id, user.Id);
            var rights = channel is null ? ChannelRights.None : people.RightsOf(channel, user, member);
            if (channel is null || !rights.CanSee)
                dto.Problem = NotVisible;
            else
                dto.Channel = ViewOf(channel, user, people, rights, member, around);
            return dto;
        }

        // The conversations in the caller's sidebar - public channels they joined, private ones their list reaches, direct
        // messages they are in; an archived one leaves it (it is still found in Browse and by its link) - and their own rows
        // in them (read marks, muting), by channel.
        private (List<Channel> Channels, Dictionary<Guid, ChannelMember> Rows) SidebarOf(User user, ChannelPeople people)
        {
            var userId = user.Id;
            var rows = memberRepository.Where(m => m.Userid == userId).ToDictionary(m => m.Channelid);
            var ids = rows.Keys.ToList();
            var channels = channelRepository
                .Where(c => c.Archivedat == null && (ids.Contains(c.Id) || c.Kind == ChannelKind.Private))
                .ToList()
                .Where(c => c.Kind == ChannelKind.Private ? people.ListPeopleOf(c).Any(u => u.Id == userId) : rows.ContainsKey(c.Id))
                .ToList();
            return (channels, rows);
        }

        // open: the channel the screen shows (an empty direct message is listed while it is open).
        private void FillSidebar(ChatDto dto, User user, ChannelPeople people, Guid? open)
        {
            var userId = user.Id;
            var (mine, own) = SidebarOf(user, people);
            var unread = UnreadOf(mine.Select(c => c.Id).ToList(), userId);
            var directIds = mine.Where(c => c.Kind == ChannelKind.Direct).Select(c => c.Id).ToList();
            var latest = directIds.Count == 0 ? new Dictionary<Guid, DateTime>() : messageRepository.Where(m => directIds.Contains(m.Channelid))
                .GroupBy(m => m.Channelid).Select(g => new { ChannelId = g.Key, Last = g.Max(m => m.Createdat) })
                .ToDictionary(x => x.ChannelId, x => x.Last);
            // A conversation is listed once something is written in it (or while it is open): one opened and left empty
            // is not, its person stays among the people.
            var directs = mine.Where(c => c.Kind == ChannelKind.Direct && (latest.ContainsKey(c.Id) || c.Id == open)).ToList();
            var rows = MembersOf(directs.Select(c => c.Id).ToList());
            var names = NamesOf(rows, user, people);
            var partners = PartnersOf(rows, userId);
            dto.Channels = mine.Where(c => c.Kind is ChannelKind.Public or ChannelKind.Private).OrderBy(c => c.Name)
                .Select(c => Item(c, c.Name ?? string.Empty, unread, own.GetValueOrDefault(c.Id), null)).ToList();
            var withAssistant = mine.FirstOrDefault(c => c.Kind == ChannelKind.Assistant);
            var last = LastMessagesOf(directs.Select(c => c.Id).Concat(withAssistant is null ? [] : [withAssistant.Id]).ToList());
            ChatChannelItemDto WithLast(ChatChannelItemDto item)
            {
                if (last.TryGetValue(item.Id, out var message))
                {
                    item.LastAt = message.Createdat;
                    item.LastText = PreviewOf(message.Body, people.Names);
                    item.LastIsMine = message.Actorid == userId;
                }
                return item;
            }
            dto.Directs = directs.OrderByDescending(c => latest.GetValueOrDefault(c.Id, c.Createdat))
                .Select(c => WithLast(Item(c, names.GetValueOrDefault(c.Id, string.Empty), unread, own.GetValueOrDefault(c.Id),
                    partners.TryGetValue(c.Id, out var partner) ? partner : null)))
                .ToList();
            // The conversation with the assistant is listed whenever it exists, on or off (user decision 2026-12-04: its
            // messages are always there; off, it is read only), and while the assistant is on before its first opening too.
            if (withAssistant is not null)
                dto.Assistant = WithLast(Item(withAssistant, people.AssistantName, unread, own.GetValueOrDefault(withAssistant.Id), Actor.AssistantId));
            else if (people.AssistantIsOn)
                dto.Assistant = new ChatChannelItemDto { Kind = nameof(ChannelKind.Assistant), Name = people.AssistantName, PersonId = Actor.AssistantId };
            dto.UnreadMentions = mine.Sum(c => unread.GetValueOrDefault(c.Id).Mentions);

            // The people with a conversation of their own (the two of them) listed above are not listed again.
            var talkedTo = partners.Values.ToHashSet();
            var positions = people.Positions.ToDictionary(p => p.Id, p => p.Name);
            dto.People = people.Users
                .Where(u => !u.Isdeleted && u.Id != userId && !talkedTo.Contains(u.Id))
                .OrderBy(u => PresenceStatus.RankOf(presence.StatusOf(u.Id))).ThenBy(u => u.Firstname).ThenBy(u => u.Lastname)
                .Select(u => new PersonOptionDto
                {
                    Id = u.Id,
                    Name = PersonName.Of(u),
                    Detail = u.Positionid is Guid position ? positions.GetValueOrDefault(position) : null
                })
                .ToList();
            dto.Presence = talkedTo.Concat(dto.People.Select(p => p.Id))
                .Select(id => (Id: id, Status: presence.StatusOf(id)))
                .Where(x => x.Status != PresenceStatus.Offline)
                .ToDictionary(x => x.Id, x => x.Status);
            // The assistant's dot, as a person's: there while it is on, none while it is off.
            if (people.AssistantIsOn)
                dto.Presence[Actor.AssistantId] = nameof(Availability.Available);
        }

        // Each conversation's latest message in the main flow that is not removed (its place: the highest number).
        private Dictionary<Guid, ChannelMessage> LastMessagesOf(List<Guid> channelIds)
        {
            if (channelIds.Count == 0)
                return new();
            var shown = messageRepository.Where(m => channelIds.Contains(m.Channelid) && m.Parentmessageid == null && !m.Isdeleted);
            var numbers = shown.GroupBy(m => m.Channelid).Select(g => new { ChannelId = g.Key, Number = g.Max(m => m.Number) }).ToList();
            var wanted = numbers.Select(n => n.Number).Distinct().ToList();
            var byChannel = numbers.ToDictionary(n => n.ChannelId, n => n.Number);
            return shown.Where(m => wanted.Contains(m.Number)).ToList()
                .Where(m => byChannel.GetValueOrDefault(m.Channelid) == m.Number)
                .ToDictionary(m => m.Channelid);
        }

        // A message as one line in the sidebar: as people read it (mentions by name), cut short; a file only: "Sent a file".
        private static string PreviewOf(string body, IReadOnlyDictionary<Guid, string> names)
        {
            var text = string.Join(' ', MessageText.PlainOf(body, names).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (text.Length == 0)
                return Text.Of("chat.sentFile");
            return text.Length > PreviewLength ? text[..(PreviewLength - 1)] + "…" : text;
        }

        private sealed record MemberRow(Guid ChannelId, Guid UserId);

        private List<MemberRow> MembersOf(List<Guid> channelIds) => channelIds.Count == 0 ? [] :
            memberRepository.Where(m => channelIds.Contains(m.Channelid))
                .Select(m => new { m.Channelid, m.Userid }).ToList()
                .Select(m => new MemberRow(m.Channelid, m.Userid)).ToList();

        // The direct messages of the caller and exactly one other person: who that is, by channel.
        private static Dictionary<Guid, Guid> PartnersOf(List<MemberRow> rows, Guid userId) =>
            rows.GroupBy(r => r.ChannelId)
                .Where(g => g.Count() == 2 && g.Any(r => r.UserId == userId))
                .ToDictionary(g => g.Key, g => g.First(r => r.UserId != userId).UserId);

        // A direct message is named by its people without the caller; alone, by the caller's own name.
        private static Dictionary<Guid, string> NamesOf(List<MemberRow> rows, User user, ChannelPeople people) =>
            rows.GroupBy(r => r.ChannelId).ToDictionary(g => g.Key, g => people.DirectNameOf(g.Select(r => r.UserId), user));

        // A channel's name as the sidebar shows it.
        private string NameOf(Channel channel, User user, ChannelPeople people) => channel.Kind switch
        {
            ChannelKind.Direct => NamesOf(MembersOf([channel.Id]), user, people).GetValueOrDefault(channel.Id, string.Empty),
            ChannelKind.Assistant => people.AssistantName,
            _ => channel.Name ?? string.Empty
        };

        private readonly record struct Unread(int Count, int Mentions);

        // Per channel: the messages by others in the main flow the person has not read (after their mark; without a mark -
        // a private channel never read - all of them), and how many of those mention the person.
        private Dictionary<Guid, Unread> UnreadOf(List<Guid> channelIds, Guid userId)
        {
            if (channelIds.Count == 0)
                return new();
            var marks = memberRepository.Where(r => r.Userid == userId);
            var unread = messageRepository.Where(m => channelIds.Contains(m.Channelid) && m.Parentmessageid == null
                && m.Actorid != userId && !m.Isdeleted
                && !marks.Any(r => r.Channelid == m.Channelid && r.Lastreadnumber >= m.Number));
            var counts = unread.GroupBy(m => m.Channelid).Select(g => new { ChannelId = g.Key, Count = g.Count() }).ToList();
            var mentions = unread.Where(m => m.Mentions.Any(n => n.Userid == userId))
                .GroupBy(m => m.Channelid).Select(g => new { ChannelId = g.Key, Count = g.Count() })
                .ToDictionary(x => x.ChannelId, x => x.Count);
            return counts.ToDictionary(c => c.ChannelId, c => new Unread(c.Count, mentions.GetValueOrDefault(c.ChannelId)));
        }

        // row: the caller's own row in it (null: none); personId: a direct message's other person.
        private static ChatChannelItemDto Item(Channel channel, string name, IReadOnlyDictionary<Guid, Unread> unread, ChannelMember? row, Guid? personId)
        {
            var counts = unread.GetValueOrDefault(channel.Id);
            return new()
            {
                Id = channel.Id,
                Kind = channel.Kind.ToString(),
                Name = name,
                Unread = counts.Count,
                Mentions = counts.Mentions,
                IsArchived = channel.Archivedat is not null,
                IsMuted = row?.Mutedat is not null,
                PersonId = personId
            };
        }

        private ChatChannelDto ViewOf(Channel channel, User user, ChannelPeople people, ChannelRights rights, ChannelMember? member, int? around)
        {
            var (rows, hasOlder, hasNewer) = Page(MainFlow(channel.Id), null, null, around);
            var channelId = channel.Id;
            var dto = new ChatChannelDto
            {
                Id = channel.Id,
                Kind = channel.Kind.ToString(),
                Name = channel.Name ?? string.Empty,
                Topic = channel.Topic,
                IsArchived = channel.Archivedat is not null,
                IsJoined = rights.IsJoined,
                CanWrite = rights.CanWrite,
                Unavailable = rights.CanWrite ? null : people.UnavailableOf(channel, user),
                CanManage = rights.CanManage,
                IsMuted = member?.Mutedat is not null,
                CanMeet = rights.CanWrite && media.IsRunning && channel.Kind != ChannelKind.Assistant,
                LastReadNumber = member?.Lastreadnumber ?? 0,
                Messages = MessagesOf(rows, user, people, rights.CanWrite),
                HasOlder = hasOlder,
                HasNewer = hasNewer
            };
            switch (channel.Kind)
            {
                case ChannelKind.Direct:
                    var ids = memberRepository.Where(m => m.Channelid == channelId).Select(m => m.Userid).ToList();
                    dto.People = people.Users.Where(u => ids.Contains(u.Id)).OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                        .Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) }).ToList();
                    dto.MemberCount = dto.People.Count;
                    dto.Name = NameOf(channel, user, people);
                    break;
                case ChannelKind.Assistant:
                    dto.Name = people.AssistantName;
                    dto.Topic = AssistantTopic;
                    break;
                case ChannelKind.Private:
                    dto.MemberCount = people.ListPeopleOf(channel).Count;
                    if (rights.CanManage)
                        dto.List = people.ListOf(channel).Select(r => people.Organization.Target(r)).ToList();
                    break;
                default:
                    dto.MemberCount = memberRepository.Where(m => m.Channelid == channelId).Count();
                    break;
            }
            return dto;
        }

        private IQueryable<ChannelMessage> MainFlow(Guid channelId) =>
            messageRepository.Where(m => m.Channelid == channelId && m.Parentmessageid == null);

        // A page of a flow (a channel's main flow, a thread's replies), oldest first: the latest ones, the ones before a
        // number, the ones written after one (catching up), or the ones around one (a hit).
        private static (List<ChannelMessage> Rows, bool HasOlder, bool HasNewer) Page(IQueryable<ChannelMessage> flow, int? before, int? after, int? around)
        {
            if (after is int since)
            {
                var newer = flow.Where(m => m.Number > since).OrderBy(m => m.Number).Take(CatchUpSize + 1).ToList();
                return (newer.Take(CatchUpSize).ToList(), false, newer.Count > CatchUpSize);
            }
            if (around is int middle)
            {
                var upTo = flow.Where(m => m.Number <= middle).OrderByDescending(m => m.Number).Take(AroundSize + 1).ToList();
                var later = flow.Where(m => m.Number > middle).OrderBy(m => m.Number).Take(AroundSize + 1).ToList();
                var window = upTo.Take(AroundSize).Reverse().Concat(later.Take(AroundSize)).ToList();
                return (window, upTo.Count > AroundSize, later.Count > AroundSize);
            }
            var query = before is int until ? flow.Where(m => m.Number < until) : flow;
            var rows = query.OrderByDescending(m => m.Number).Take(PageSize + 1).ToList();
            return (rows.Take(PageSize).OrderBy(m => m.Number).ToList(), rows.Count > PageSize, false);
        }

        // Found messages with where they are (from many channels: nothing on them is changed from a list of hits).
        private List<ChatHitDto> HitsOf(List<ChannelMessage> rows, IReadOnlyDictionary<Guid, Channel> channels, User user, ChannelPeople people)
        {
            var directIds = rows.Select(m => m.Channelid).Distinct().Where(id => channels[id].Kind == ChannelKind.Direct).ToList();
            var directNames = NamesOf(MembersOf(directIds), user, people);
            var roots = rows.Where(m => m.Parentmessageid is not null).Select(m => m.Parentmessageid!.Value).Distinct().ToList();
            var rootNumbers = roots.Count == 0 ? new Dictionary<Guid, int>() : messageRepository.Where(m => roots.Contains(m.Id))
                .Select(m => new { m.Id, m.Number }).ToDictionary(m => m.Id, m => m.Number);
            var messages = MessagesOf(rows, user, people, false);
            return rows.Select((m, at) =>
            {
                var channel = channels[m.Channelid];
                return new ChatHitDto
                {
                    ChannelId = channel.Id,
                    ChannelName = channel.Kind == ChannelKind.Direct ? directNames.GetValueOrDefault(channel.Id, string.Empty)
                        : channel.Kind == ChannelKind.Assistant ? people.AssistantName : channel.Name ?? string.Empty,
                    ChannelKind = channel.Kind.ToString(),
                    OpenAt = m.Parentmessageid is Guid root ? rootNumbers.GetValueOrDefault(root, m.Number) : m.Number,
                    Message = messages[at]
                };
            }).ToList();
        }

        // canWrite: the caller may write in the channel (not archived; the assistant's while it is on) - their own messages can change.
        private List<ChatMessageDto> MessagesOf(List<ChannelMessage> rows, User user, ChannelPeople people, bool canWrite)
        {
            var ids = rows.Select(m => m.Id).ToList();
            if (ids.Count == 0)
                return [];
            var edited = versionRepository.Where(v => ids.Contains(v.Channelmessageid)).Select(v => v.Channelmessageid).Distinct().ToHashSet();
            var roots = rows.Where(m => m.Parentmessageid is null).Select(m => m.Id).ToList();
            var threads = messageRepository.Where(m => m.Parentmessageid != null && roots.Contains(m.Parentmessageid.Value) && !m.Isdeleted)
                .GroupBy(m => m.Parentmessageid!.Value)
                .Select(g => new { Id = g.Key, Count = g.Count(), Last = g.Max(m => m.Createdat) })
                .ToDictionary(t => t.Id, t => (t.Count, t.Last));
            // Each emoji once per message, in the order it was first given; its people in the order they gave it.
            var reactions = reactionRepository.Where(r => ids.Contains(r.Channelmessageid))
                .OrderBy(r => r.Createdat).ThenBy(r => r.Id)
                .Select(r => new { r.Channelmessageid, r.Emoji, r.Userid })
                .ToList()
                .GroupBy(r => r.Channelmessageid)
                .ToDictionary(g => g.Key, g => g.GroupBy(r => r.Emoji, StringComparer.Ordinal).Select(e => new ChatReactionDto
                {
                    Emoji = e.Key,
                    Count = e.Count(),
                    Mine = e.Any(r => r.Userid == user.Id),
                    Names = e.Select(r => people.Names.GetValueOrDefault(r.Userid, Text.Of("chat.unknownPerson"))).ToList()
                }).ToList());
            var files = messageFileRepository.Where(f => ids.Contains(f.Channelmessageid))
                .OrderBy(f => f.File!.Createdat).ThenBy(f => f.Fileid)
                .Select(f => new { f.Channelmessageid, f.Fileid, f.File!.Filename, f.File.Contenttype, f.File.Size })
                .ToList()
                .GroupBy(f => f.Channelmessageid)
                .ToDictionary(g => g.Key, g => g.Select(f => new ChatFileDto
                {
                    Id = f.Fileid,
                    Name = f.Filename,
                    Url = fileLinks.UrlOf(f.Fileid),
                    IsImage = FileTypes.IsImage(f.Contenttype),
                    Size = f.Size
                }).ToList());
            var cards = MeetingsOf(ids, rows, people);
            return rows.Select(m =>
            {
                var removed = m.Isdeleted;
                var thread = threads.GetValueOrDefault(m.Id);
                return new ChatMessageDto
                {
                    Id = m.Id,
                    ChannelId = m.Channelid,
                    Number = m.Number,
                    AuthorId = m.Actorid,
                    AuthorName = people.Names.GetValueOrDefault(m.Actorid, Text.Of("chat.unknownPerson")),
                    Body = removed ? string.Empty : m.Body,
                    IsDeleted = removed,
                    IsEdited = !removed && edited.Contains(m.Id),
                    CreatedAt = m.Createdat,
                    CanEdit = canWrite && !removed && m.Actorid == user.Id && !cards.ContainsKey(m.Id),
                    Meeting = cards.GetValueOrDefault(m.Id),
                    ParentId = m.Parentmessageid,
                    ReplyCount = thread.Count,
                    LastReplyAt = thread.Count > 0 ? thread.Last : null,
                    IsPinned = !removed && m.Pinnedat is not null,
                    Reactions = removed ? [] : reactions.GetValueOrDefault(m.Id) ?? [],
                    Files = removed ? [] : files.GetValueOrDefault(m.Id) ?? [],
                    Mentions = removed ? [] : MessageText.MentionsOf(m.Body)
                        .Select(id => new PersonOptionDto { Id = id, Name = people.Names.GetValueOrDefault(id, Text.Of("chat.unknownPerson")) }).ToList()
                };
            }).ToList();
        }

        // The meetings among the messages (their cards): who is in each now, how many came, how long an ended one was.
        private Dictionary<Guid, ChatMeetingDto> MeetingsOf(List<Guid> messageIds, List<ChannelMessage> rows, ChannelPeople people)
        {
            var found = meetingRepository.Where(m => messageIds.Contains(m.Channelmessageid))
                .Select(m => new { m.Id, m.Channelmessageid, m.Endedat }).ToList();
            if (found.Count == 0)
                return new();
            var meetingIds = found.Select(m => m.Id).ToList();
            var visits = participantRepository.Where(p => meetingIds.Contains(p.Meetingid))
                .Select(p => new { p.Meetingid, p.Actorid, p.Leftat }).ToList();
            var started = rows.ToDictionary(m => m.Id, m => m.Createdat);
            return found.ToDictionary(m => m.Channelmessageid, m =>
            {
                var its = visits.Where(v => v.Meetingid == m.Id).ToList();
                return new ChatMeetingDto
                {
                    Id = m.Id,
                    IsEnded = m.Endedat is not null,
                    People = its.Where(v => v.Leftat == null).Select(v => v.Actorid).Distinct()
                        .Select(id => new PersonOptionDto { Id = id, Name = people.Names.GetValueOrDefault(id, Text.Of("notifications.someone")) })
                        .OrderBy(p => p.Name)
                        .ToList(),
                    Attended = its.Select(v => v.Actorid).Distinct().Count(),
                    Minutes = m.Endedat is DateTime ended
                        ? (int)Math.Max(1, Math.Round((ended - started[m.Channelmessageid]).TotalMinutes))
                        : null
                };
            });
        }

        private static ServiceResult<T> Fail<T>(ChatProblem problem) => ServiceResult<T>.Fail(problem.Message, problem.Status);
    }
}
