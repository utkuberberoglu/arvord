using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Processes;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;

namespace App.Application.Features.Chat
{
    /// <summary>Why something was not done in the chat, as the screen shows it.</summary>
    public sealed record ChatProblem(string Message, HttpStatusCode Status = HttpStatusCode.BadRequest);

    /// <summary>
    /// The one gate the chat is written through: a channel opened, changed, archived, joined or left; a message written
    /// (its number given under the channel's lock; a reply under its thread; its attachments, mentions and search text
    /// with it), edited (the text it replaces kept), removed (soft), reacted to, pinned; how far someone has read, whether
    /// they muted it. Screen services decide who may ask (ChannelAccess); the rules of the data are here. Each write is one
    /// transaction.
    /// </summary>
    public interface IChannelBook
    {
        /// <summary>A public or private channel; its opener joins it (a private one's list is made to reach them).</summary>
        Task<(Channel? Channel, ChatProblem? Problem)> CreateAsync(ChannelKind kind, string? name, string? topic,
            IReadOnlyList<AssigneeRequest>? people, User actor, ChannelPeople directory);

        /// <summary>The direct message of exactly these people and the caller: the one there is, or a new one.</summary>
        Task<(Channel? Channel, ChatProblem? Problem)> OpenDirectAsync(IReadOnlyCollection<Guid> userIds, User actor);

        /// <summary>Renames it, sets its topic, changes a private channel's people; what is null stays.</summary>
        Task<ChatProblem?> SaveAsync(Guid channelId, string? name, string? topic, IReadOnlyList<AssigneeRequest>? people, ChannelPeople directory);

        Task<ChatProblem?> ArchiveAsync(Guid channelId);

        /// <summary>A public channel only: into the person's sidebar, read up to now.</summary>
        Task<ChatProblem?> JoinAsync(Guid channelId, User user);

        Task<ChatProblem?> LeaveAsync(Guid channelId, User user);

        /// <summary>
        /// A message: in the channel's main flow, or (parentId) a reply in the thread of that message (one level: a reply
        /// to a reply goes under the same message). fileIds: the writer's own uploads, attached to nothing yet.
        /// </summary>
        Task<(ChannelMessage? Message, ChatProblem? Problem)> PostAsync(Guid channelId, string? body, Guid? parentId,
            IReadOnlyList<Guid>? fileIds, User actor, ChannelPeople directory);

        /// <summary>The person's conversation with the assistant: the one there is, or a new one.</summary>
        Task<(Channel? Channel, ChatProblem? Problem)> OpenAssistantAsync(User actor);

        /// <summary>The assistant's answer in that conversation (parentId: in the thread the question was in); its text mentions nobody.</summary>
        Task<(ChannelMessage? Message, ChatProblem? Problem)> PostAnswerAsync(Guid channelId, string? body, Guid? parentId, ChannelPeople directory);

        /// <summary>Only who wrote it, never a meeting's card; the text it replaces is kept (ChannelMessageVersions), its mentions follow the new text.</summary>
        Task<(ChannelMessage? Message, ChatProblem? Problem)> EditAsync(Guid messageId, string? body, User actor, ChannelPeople directory);

        /// <summary>Only who wrote it; soft - the text stays in the row (it is unpinned).</summary>
        Task<(ChannelMessage? Message, ChatProblem? Problem)> DeleteAsync(Guid messageId, User actor);

        /// <summary>Gives the reaction, or takes it back when the person had given it.</summary>
        Task<(ChannelMessage? Message, ChatProblem? Problem)> ReactAsync(Guid messageId, string? emoji, User user);

        Task<(ChannelMessage? Message, ChatProblem? Problem)> PinAsync(Guid messageId, bool pinned);

        /// <summary>The person has read up to this number (never back).</summary>
        Task<ChatProblem?> ReadAsync(Guid channelId, int number, User user);

        /// <summary>
        /// Mutes the conversation for the person, or unmutes it - one in their sidebar: a public channel they joined, a
        /// private one they are in (its row comes now if they never read it), a direct message.
        /// </summary>
        Task<ChatProblem?> MuteAsync(Guid channelId, bool muted, User user);
    }

    public class ChannelBook(
        IGenericRepository<Channel> channelRepository,
        IGenericRepository<ChannelMember> memberRepository,
        IGenericRepository<ChannelMessage> messageRepository,
        IGenericRepository<ChannelMessageVersion> versionRepository,
        IGenericRepository<ChannelMessageReaction> reactionRepository,
        IGenericRepository<ChannelMessageFile> messageFileRepository,
        IGenericRepository<ChannelMessageMention> mentionRepository,
        IGenericRepository<UploadedFile> fileRepository,
        IGenericRepository<Meeting> meetingRepository,
        IUserRepository userRepository,
        IAssignmentRepository assignmentRepository,
        IAssignmentLists assignmentLists,
        IProcessDataStore dataStore,
        IAppLocks locks,
        IUnitOfWork unitOfWork,
        IOptions<ChatOption> options) : IChannelBook
    {
        private const int NameLength = 80;
        private const int TopicLength = 250;
        private static string ListTypes => Text.Of("chat.listTypes");
        private static ChatProblem ChannelNotFound => new(Text.Of("chat.channelNotFound"), HttpStatusCode.NotFound);
        private static ChatProblem MessageNotFound => new(Text.Of("chat.messageNotFound"), HttpStatusCode.NotFound);
        private static ChatProblem Archived => new(Text.Of("chat.archived"), HttpStatusCode.Conflict);
        private static ChatProblem NotTheWriter => new(Text.Of("chat.notTheWriter"), HttpStatusCode.Forbidden);

        // Names are checked and written one at a time (a name is the channels' own, across all of them).
        private const string NamesLock = "chat.names";
        // Direct messages too: two people opening the same one at once get one.
        private const string DirectLock = "chat.direct";
        private static string ChannelLock(Guid id) => $"chat.channel:{id:N}";

        public async Task<(Channel? Channel, ChatProblem? Problem)> CreateAsync(ChannelKind kind, string? name, string? topic,
            IReadOnlyList<AssigneeRequest>? people, User actor, ChannelPeople directory)
        {
            if (kind is not (ChannelKind.Public or ChannelKind.Private))
                return (null, new(Text.Of("chat.publicOrPrivate")));
            var (cleanName, nameProblem) = NameOf(name);
            if (nameProblem is not null)
                return (null, nameProblem);
            var (cleanTopic, topicProblem) = TopicOf(topic);
            if (topicProblem is not null)
                return (null, topicProblem);

            var now = DateTime.UtcNow;
            Assignment? list = null;
            if (kind == ChannelKind.Private)
            {
                if (people is null || people.Count == 0)
                    return (null, new(Text.Of("chat.choosePeople")));
                var (made, listProblem) = await assignmentLists.ReplaceAsync(null, people, AssigneeTypes.People, ListTypes);
                if (listProblem is not null || made is null)
                    return (null, new(listProblem ?? Text.Of("chat.choosePeople")));
                // Whoever opens it is in it: added by name when the list does not reach them.
                if (!directory.Reaches(made.Assignees.ToList(), actor.Id))
                    made.Assignees.Add(new Assignee { Assigneetype = "User", Userid = actor.Id, Createdat = now });
                if (!directory.Reaches(made.Assignees.ToList(), actor.Id))
                    return (null, new(Text.Of("chat.notInIt")));
                list = made;
            }

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(NamesLock);
            if (channelRepository.Where(c => c.Name == cleanName).Any())
                return (null, new(Text.Of("chat.nameTaken")));
            var channel = new Channel
            {
                Id = Guid.NewGuid(),
                Kind = kind,
                Name = cleanName,
                Topic = cleanTopic,
                Assignment = list,
                Createdat = now
            };
            channel.Members.Add(new ChannelMember { Id = Guid.NewGuid(), Channelid = channel.Id, Userid = actor.Id, Createdat = now });
            await channelRepository.AddAsync(channel);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (channel, null);
        }

        public async Task<(Channel? Channel, ChatProblem? Problem)> OpenDirectAsync(IReadOnlyCollection<Guid> userIds, User actor)
        {
            var wanted = userIds.Append(actor.Id).Distinct().ToList();
            var found = userRepository.Where(u => wanted.Contains(u.Id) && !u.Isdeleted).Select(u => u.Id).ToList();
            if (found.Count != wanted.Count)
                return (null, new(Text.Of("chat.chooseOrganizationPeople")));

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(DirectLock);
            if (FindDirect(wanted, actor.Id) is Guid existing)
                return (await channelRepository.GetByIdAsync(existing), null);
            var now = DateTime.UtcNow;
            var channel = new Channel { Id = Guid.NewGuid(), Kind = ChannelKind.Direct, Createdat = now };
            foreach (var id in wanted)
                channel.Members.Add(new ChannelMember { Id = Guid.NewGuid(), Channelid = channel.Id, Userid = id, Createdat = now });
            await channelRepository.AddAsync(channel);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (channel, null);
        }

        public async Task<(Channel? Channel, ChatProblem? Problem)> OpenAssistantAsync(User actor)
        {
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(DirectLock);
            var userId = actor.Id;
            var mine = memberRepository.Where(m => m.Userid == userId && m.Channel!.Kind == ChannelKind.Assistant)
                .Select(m => (Guid?)m.Channelid).FirstOrDefault();
            if (mine is Guid existing)
                return (await channelRepository.GetByIdAsync(existing), null);
            var now = DateTime.UtcNow;
            var channel = new Channel { Id = Guid.NewGuid(), Kind = ChannelKind.Assistant, Createdat = now };
            channel.Members.Add(new ChannelMember { Id = Guid.NewGuid(), Channelid = channel.Id, Userid = userId, Createdat = now });
            await channelRepository.AddAsync(channel);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (channel, null);
        }

        public async Task<(ChannelMessage? Message, ChatProblem? Problem)> PostAnswerAsync(Guid channelId, string? body, Guid? parentId, ChannelPeople directory)
        {
            var (text, problem) = BodyOf(body, false);
            if (problem is not null)
                return (null, problem);
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(ChannelLock(channelId));
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null || channel.Kind != ChannelKind.Assistant)
                return (null, ChannelNotFound);
            var (root, parentProblem) = RootOf(channelId, parentId);
            if (parentProblem is not null)
                return (null, parentProblem);
            var message = new ChannelMessage
            {
                Id = Guid.NewGuid(),
                Channelid = channelId,
                Number = LastNumberOf(channelId) + 1,
                Actorid = Actor.AssistantId,
                Body = text,
                Createdat = DateTime.UtcNow,
                Parentmessageid = root,
                Searchtext = MessageText.SearchTextOf(text, directory.Names)
            };
            await messageRepository.AddAsync(message);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (message, null);
        }

        // The message a new one goes under: one level, so a reply to a reply goes under the same message.
        private (Guid? Root, ChatProblem? Problem) RootOf(Guid channelId, Guid? parentId)
        {
            if (parentId is not Guid asked)
                return (null, null);
            var parent = messageRepository.Where(m => m.Id == asked && m.Channelid == channelId)
                .Select(m => new { m.Id, m.Parentmessageid, m.Isdeleted }).FirstOrDefault();
            return parent is null || parent.Isdeleted
                ? (null, new(Text.Of("chat.replyGone"), HttpStatusCode.NotFound))
                : (parent.Parentmessageid ?? parent.Id, null);
        }

        // The caller's direct message whose people are exactly these.
        private Guid? FindDirect(List<Guid> people, Guid callerId)
        {
            var mine = memberRepository.Where(m => m.Userid == callerId && m.Channel!.Kind == ChannelKind.Direct)
                .Select(m => m.Channelid).ToList();
            if (mine.Count == 0)
                return null;
            var rows = memberRepository.Where(m => mine.Contains(m.Channelid)).Select(m => new { m.Channelid, m.Userid }).ToList();
            var wanted = people.ToHashSet();
            return rows.GroupBy(r => r.Channelid)
                .Where(g => g.Count() == wanted.Count && g.All(r => wanted.Contains(r.Userid)))
                .Select(g => (Guid?)g.Key)
                .FirstOrDefault();
        }

        public async Task<ChatProblem?> SaveAsync(Guid channelId, string? name, string? topic, IReadOnlyList<AssigneeRequest>? people, ChannelPeople directory)
        {
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(NamesLock);
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return ChannelNotFound;
            if (channel.Kind == ChannelKind.Direct)
                return new(Text.Of("chat.directNothingToChange"));
            if (channel.Archivedat is not null)
                return Archived;
            if (name is not null)
            {
                var (cleanName, nameProblem) = NameOf(name);
                if (nameProblem is not null)
                    return nameProblem;
                if (cleanName != channel.Name && channelRepository.Where(c => c.Name == cleanName && c.Id != channel.Id).Any())
                    return new(Text.Of("chat.nameTaken"));
                channel.Name = cleanName;
            }
            if (topic is not null)
            {
                var (cleanTopic, topicProblem) = TopicOf(topic);
                if (topicProblem is not null)
                    return topicProblem;
                channel.Topic = cleanTopic;
            }
            if (people is not null)
            {
                if (channel.Kind != ChannelKind.Private)
                    return new(Text.Of("chat.onlyPrivateHasList"));
                if (people.Count == 0)
                    return new(Text.Of("chat.privateNeedsPeople"));
                var current = await assignmentRepository.GetListAsync(channel.Assignmentid);
                var (list, listProblem) = await assignmentLists.ReplaceAsync(current, people, AssigneeTypes.People, ListTypes);
                if (listProblem is not null || list is null)
                    return new(listProblem ?? Text.Of("chat.privateNeedsPeople"));
                if (directory.CountOf(list.Assignees.ToList()) == 0)
                    return new(Text.Of("chat.nobodyInIt"));
                channel.Assignment = list;
            }
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }

        public async Task<ChatProblem?> ArchiveAsync(Guid channelId)
        {
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return ChannelNotFound;
            if (channel.Kind == ChannelKind.Direct)
                return new(Text.Of("chat.directNotArchived"));
            if (channel.Archivedat is not null)
                return null;
            channel.Archivedat = DateTime.UtcNow;
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<ChatProblem?> JoinAsync(Guid channelId, User user)
        {
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return ChannelNotFound;
            if (channel.Kind != ChannelKind.Public)
                return new(Text.Of("chat.onlyPublicJoined"));
            if (channel.Archivedat is not null)
                return Archived;
            if (memberRepository.Where(m => m.Channelid == channelId && m.Userid == user.Id).Any())
                return null;
            // Joining starts from now: what was written before is there to read, not unread.
            await memberRepository.AddAsync(new ChannelMember
            {
                Id = Guid.NewGuid(),
                Channelid = channelId,
                Userid = user.Id,
                Lastreadnumber = LastNumberOf(channelId),
                Createdat = DateTime.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<ChatProblem?> LeaveAsync(Guid channelId, User user)
        {
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return ChannelNotFound;
            if (channel.Kind != ChannelKind.Public)
                return new(channel.Kind == ChannelKind.Private
                    ? Text.Of("chat.privateByList")
                    : Text.Of("chat.directNotLeft"));
            var member = memberRepository.Where(m => m.Channelid == channelId && m.Userid == user.Id).FirstOrDefault();
            if (member is null)
                return null;
            memberRepository.Delete(member);
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<(ChannelMessage? Message, ChatProblem? Problem)> PostAsync(Guid channelId, string? body, Guid? parentId,
            IReadOnlyList<Guid>? fileIds, User actor, ChannelPeople directory)
        {
            var files = (fileIds ?? []).Distinct().ToList();
            var (text, problem) = BodyOf(body, files.Count > 0);
            if (problem is not null)
                return (null, problem);
            if (FilesProblem(files, actor) is { } fileProblem)
                return (null, fileProblem);

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(ChannelLock(channelId)); // the numbers are the channel's
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return (null, ChannelNotFound);
            if (channel.Archivedat is not null)
                return (null, Archived);
            var (root, parentProblem) = RootOf(channelId, parentId);
            if (parentProblem is not null)
                return (null, parentProblem);
            var now = DateTime.UtcNow;
            var last = LastNumberOf(channelId);
            var message = new ChannelMessage
            {
                Id = Guid.NewGuid(),
                Channelid = channelId,
                Number = last + 1,
                Actorid = actor.Id,
                Body = text,
                Createdat = now,
                Parentmessageid = root,
                Searchtext = MessageText.SearchTextOf(text, directory.Names)
            };
            foreach (var file in files)
                message.Files.Add(new ChannelMessageFile { Fileid = file, Channelmessageid = message.Id });
            foreach (var person in MentionedIn(text, directory))
                message.Mentions.Add(new ChannelMessageMention { Channelmessageid = message.Id, Userid = person });
            await messageRepository.AddAsync(message);

            // What one writes in the main flow is read up to it (a reply in a thread leaves the mark where it is). Writing
            // in a public channel joins it.
            var member = memberRepository.Where(m => m.Channelid == channelId && m.Userid == actor.Id).FirstOrDefault();
            if (member is not null && root is null)
            {
                member.Lastreadnumber = message.Number;
                memberRepository.Update(member);
            }
            else if (member is null && channel.Kind != ChannelKind.Direct)
                await memberRepository.AddAsync(new ChannelMember
                {
                    Id = Guid.NewGuid(),
                    Channelid = channelId,
                    Userid = actor.Id,
                    Lastreadnumber = root is null ? message.Number : last,
                    Createdat = now
                });
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (message, null);
        }

        public async Task<(ChannelMessage? Message, ChatProblem? Problem)> EditAsync(Guid messageId, string? body, User actor, ChannelPeople directory)
        {
            var (message, found) = await WritersMessageAsync(messageId, actor);
            if (found is not null)
                return (null, found);
            // A meeting's card is the meeting itself in the conversation: its text is not the starter's to change.
            if (meetingRepository.Where(m => m.Channelmessageid == messageId).Any())
                return (null, new ChatProblem(Text.Of("chat.meetingCardNotEdited")));
            var hasFiles = messageFileRepository.Where(f => f.Channelmessageid == messageId).Any();
            var (text, problem) = BodyOf(body, hasFiles);
            if (problem is not null)
                return (null, problem);
            if (message!.Body == text)
                return (message, null);

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(ChannelLock(message.Channelid));
            await versionRepository.AddAsync(new ChannelMessageVersion
            {
                Id = Guid.NewGuid(),
                Channelmessageid = message.Id,
                Body = message.Body,
                Createdat = DateTime.UtcNow
            });
            message.Body = text;
            message.Searchtext = MessageText.SearchTextOf(text, directory.Names);
            // The mentions follow the new text: the ones gone are taken out, the new ones added.
            var wanted = MentionedIn(text, directory).ToHashSet();
            var kept = mentionRepository.Where(m => m.Channelmessageid == message.Id).ToList();
            foreach (var gone in kept.Where(m => !wanted.Contains(m.Userid)))
                mentionRepository.Delete(gone);
            foreach (var person in wanted.Where(p => kept.All(m => m.Userid != p)))
                await mentionRepository.AddAsync(new ChannelMessageMention { Channelmessageid = message.Id, Userid = person });
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (message, null);
        }

        public async Task<(ChannelMessage? Message, ChatProblem? Problem)> DeleteAsync(Guid messageId, User actor)
        {
            var (message, found) = await WritersMessageAsync(messageId, actor);
            if (found is not null)
                return (null, found);
            message!.Isdeleted = true;
            message.Pinnedat = null; // a removed message is not pinned any more
            await unitOfWork.SaveChangesAsync();
            return (message, null);
        }

        public async Task<(ChannelMessage? Message, ChatProblem? Problem)> ReactAsync(Guid messageId, string? emoji, User user)
        {
            if (MessageText.EmojiOf(emoji) is not string clean)
                return (null, new(Text.Of("chat.chooseEmoji")));
            var (message, problem) = await OpenMessageAsync(messageId);
            if (problem is not null)
                return (null, problem);
            // Under the channel's lock: two quick clicks give and take back, never give twice.
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(ChannelLock(message!.Channelid));
            var given = reactionRepository.Where(r => r.Channelmessageid == messageId && r.Userid == user.Id && r.Emoji == clean).FirstOrDefault();
            if (given is null)
                await reactionRepository.AddAsync(new ChannelMessageReaction
                {
                    Id = Guid.NewGuid(),
                    Channelmessageid = messageId,
                    Userid = user.Id,
                    Emoji = clean,
                    Createdat = DateTime.UtcNow
                });
            else
                reactionRepository.Delete(given);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return (message, null);
        }

        public async Task<(ChannelMessage? Message, ChatProblem? Problem)> PinAsync(Guid messageId, bool pinned)
        {
            var (message, problem) = await OpenMessageAsync(messageId);
            if (problem is not null)
                return (null, problem);
            if (pinned == (message!.Pinnedat is not null))
                return (message, null);
            message.Pinnedat = pinned ? DateTime.UtcNow : null;
            await unitOfWork.SaveChangesAsync();
            return (message, null);
        }

        // The message, tracked, when it is there and its channel is not archived.
        private async Task<(ChannelMessage? Message, ChatProblem? Problem)> OpenMessageAsync(Guid messageId)
        {
            var message = await messageRepository.GetByIdAsync(messageId);
            if (message is null || message.Isdeleted)
                return (null, MessageNotFound);
            var channel = await channelRepository.GetByIdAsync(message.Channelid);
            if (channel?.Archivedat is not null)
                return (null, Archived);
            return (message, null);
        }

        // The message, tracked, when the person wrote it and it can still change.
        private async Task<(ChannelMessage? Message, ChatProblem? Problem)> WritersMessageAsync(Guid messageId, User actor)
        {
            var (message, problem) = await OpenMessageAsync(messageId);
            if (problem is not null)
                return (null, problem);
            return message!.Actorid == actor.Id ? (message, null) : (null, NotTheWriter);
        }

        public async Task<ChatProblem?> ReadAsync(Guid channelId, int number, User user)
        {
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return ChannelNotFound;
            var read = Math.Clamp(number, 0, LastNumberOf(channelId));
            var member = memberRepository.Where(m => m.Channelid == channelId && m.Userid == user.Id).FirstOrDefault();
            if (member is null)
            {
                // A public channel's reader who has not joined keeps no mark; a private channel's comes with the first read.
                if (channel.Kind != ChannelKind.Private)
                    return null;
                await memberRepository.AddAsync(new ChannelMember
                {
                    Id = Guid.NewGuid(),
                    Channelid = channelId,
                    Userid = user.Id,
                    Lastreadnumber = read,
                    Createdat = DateTime.UtcNow
                });
            }
            else if (read > member.Lastreadnumber)
            {
                member.Lastreadnumber = read;
                memberRepository.Update(member);
            }
            else
                return null;
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<ChatProblem?> MuteAsync(Guid channelId, bool muted, User user)
        {
            var channel = await channelRepository.GetByIdAsync(channelId);
            if (channel is null)
                return ChannelNotFound;
            var member = memberRepository.Where(m => m.Channelid == channelId && m.Userid == user.Id).FirstOrDefault();
            var now = DateTime.UtcNow;
            if (member is null)
            {
                if (channel.Kind != ChannelKind.Private)
                    return new(Text.Of("chat.joinFirst"));
                if (!muted)
                    return null;
                await memberRepository.AddAsync(new ChannelMember
                {
                    Id = Guid.NewGuid(),
                    Channelid = channelId,
                    Userid = user.Id,
                    Mutedat = now,
                    Createdat = now
                });
            }
            else if ((member.Mutedat is not null) != muted)
            {
                member.Mutedat = muted ? now : null;
                memberRepository.Update(member);
            }
            else
                return null;
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        // The channel's last number: its newest message's, or a read mark beyond it (the messages up to the mark went when
        // their retention ended) - so a number is never given again to people who have read that far.
        private int LastNumberOf(Guid channelId) => Math.Max(
            messageRepository.Where(m => m.Channelid == channelId).Select(m => (int?)m.Number).Max() ?? 0,
            memberRepository.Where(m => m.Channelid == channelId).Select(m => (int?)m.Lastreadnumber).Max() ?? 0);

        // The people the text mentions who are in the organization.
        private static IEnumerable<Guid> MentionedIn(string text, ChannelPeople directory)
        {
            var active = directory.Users.Where(u => !u.Isdeleted).Select(u => u.Id).ToHashSet();
            return MessageText.MentionsOf(text).Where(active.Contains);
        }

        // Files go with a message only when they are the writer's own uploads, attached to no message yet.
        private ChatProblem? FilesProblem(List<Guid> files, User actor)
        {
            if (files.Count == 0)
                return null;
            var own = fileRepository.Where(f => files.Contains(f.Id) && f.Actorid == actor.Id).Count();
            if (own != files.Count)
                return new(Text.Of("chat.fileNotYours"));
            if (messageFileRepository.Where(f => files.Contains(f.Fileid)).Any())
                return new(Text.Of("chat.fileOnOtherMessage"));
            return null;
        }

        // A channel's name as it is kept: without a leading "#", without spaces around it.
        private static (string Name, ChatProblem? Problem) NameOf(string? name)
        {
            var clean = (name ?? string.Empty).Trim().TrimStart('#').Trim();
            if (clean.Length == 0)
                return (clean, new(Text.Of("chat.nameChannel")));
            if (clean.Length > NameLength)
                return (clean, new(Text.Of("chat.nameTooLong", new { max = NameLength })));
            return (clean, null);
        }

        private static (string? Topic, ChatProblem? Problem) TopicOf(string? topic)
        {
            var clean = topic?.Trim() ?? string.Empty;
            if (clean.Length > TopicLength)
                return (null, new(Text.Of("chat.topicTooLong", new { max = TopicLength })));
            return (clean.Length == 0 ? null : clean, null);
        }

        // A message as it is kept: one kind of line break, no blank lines around it. Empty only with an attachment.
        private (string Body, ChatProblem? Problem) BodyOf(string? body, bool hasFiles)
        {
            var clean = (body ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (clean.Length == 0 && !hasFiles)
                return (clean, new(Text.Of("chat.writeFirst")));
            var max = Math.Max(1, options.Value.MaxMessageLength);
            if (clean.Length > max)
                return (clean, new(Text.Of("chat.messageTooLong", new { max = $"{max:N0}" })));
            return (clean, null);
        }
    }
}
