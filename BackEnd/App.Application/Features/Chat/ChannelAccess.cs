using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Assistant;
using App.Application.Features.Projects;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Chat
{
    /// <summary>What a person may do in a channel; IsJoined: it is in their sidebar.</summary>
    public sealed record ChannelRights(bool CanSee, bool CanWrite, bool CanManage, bool IsJoined)
    {
        public static readonly ChannelRights None = new(false, false, false, false);
    }

    /// <summary>
    /// The one place that answers "who may see this channel, write in it and run it - and whom does its news go to"
    /// (user decision 2026-10-15). Public: everyone sees it and may write (writing joins it); whoever has joined runs it,
    /// and administrators. Private: the people its list reaches (the organization at this moment, no delegates) see it,
    /// write in it and run it. Direct and Assistant: its people see it and write in it; nobody renames one. An archived
    /// channel is seen, not written to; so is a conversation with the assistant while the assistant is off (user decision
    /// 2026-12-04: its messages stay readable, nothing new goes in). Administrators never see a private channel, a direct
    /// message or a person's conversation with the assistant.
    /// </summary>
    public interface IChannelAccess
    {
        /// <summary>Who is calling (null: nobody chosen, or a deleted person).</summary>
        Task<User?> CallerAsync();

        /// <summary>The organization, the private channels' lists, who is an administrator and whether the assistant is on - loaded once for a request.</summary>
        Task<ChannelPeople> LoadAsync();

        /// <summary>The person's row in the channel (their own state), not tracked; null: none.</summary>
        ChannelMember? MemberOf(Guid channelId, Guid userId);

        /// <summary>Whom the channel's news goes to: a public channel's joined people, a private one's list, a direct message's people.</summary>
        List<Guid> AudienceOf(Channel channel, ChannelPeople people);
    }

    public class ChannelAccess(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        App.Application.Features.Caching.IOrganizationRows organization,
        IGenericRepository<Channel> channelRepository,
        IGenericRepository<ChannelMember> memberRepository,
        IGenericRepository<Assignee> assigneeRepository,
        IPermissionResolver permissionResolver,
        IAssistantMachineService assistantMachines,
        Microsoft.Extensions.Options.IOptions<App.Domain.Options.AssistantOption> assistant) : IChannelAccess
    {
        public async Task<User?> CallerAsync() =>
            currentUser.UserId is Guid id && await userRepository.GetByIdAsync(id) is { Isdeleted: false } user ? user : null;

        public async Task<ChannelPeople> LoadAsync()
        {
            // The shared copy of the organization (the chat's sidebar and badge ask on every open and every message).
            var org = await organization.GetAsync();
            var (users, positions, departments) = (org.Users, org.Positions, org.Departments);
            var listIds = channelRepository.Where(c => c.Kind == ChannelKind.Private && c.Assignmentid != null)
                .Select(c => c.Assignmentid!.Value).ToList();
            List<Assignee> rows = listIds.Count == 0 ? [] : assigneeRepository.Where(a => listIds.Contains(a.Assignmentid)).ToList();
            var lists = rows.GroupBy(r => r.Assignmentid).ToDictionary(g => g.Key, g => (IReadOnlyList<Assignee>)g.ToList());
            return new ChannelPeople(users, positions, departments, lists, await permissionResolver.LoadAsync(), assistant.Value.Name,
                assistantMachines.IsOn());
        }

        public ChannelMember? MemberOf(Guid channelId, Guid userId) =>
            memberRepository.Where(m => m.Channelid == channelId && m.Userid == userId).FirstOrDefault();

        public List<Guid> AudienceOf(Channel channel, ChannelPeople people) => channel.Kind == ChannelKind.Private
            ? people.ListPeopleOf(channel).Select(u => u.Id).ToList()
            : memberRepository.Where(m => m.Channelid == channel.Id).Select(m => m.Userid).ToList();
    }

    /// <summary>
    /// The organization and the private channels' lists at one moment, with the rights of the channels applied to them.
    /// assistantIsOn: the assistant is on (IAssistantMachineService.IsOn) - its conversations take messages.
    /// </summary>
    public sealed class ChannelPeople(List<User> users, List<Position> positions, List<Department> departments,
        IReadOnlyDictionary<Guid, IReadOnlyList<Assignee>> lists, Grants grants, string assistantName, bool assistantIsOn)
    {
        private readonly Assignees organization = Assignees.OrganizationOnly(users, positions, departments);
        private Dictionary<Guid, string>? names;

        public List<User> Users => users;
        /// <summary>What the assistant is called.</summary>
        public string AssistantName => assistantName;
        /// <summary>The assistant is on: its conversations take messages, and one is offered before its first opening.</summary>
        public bool AssistantIsOn => assistantIsOn;
        /// <summary>Everyone's name as the chat shows it, by Id: the people, and the assistant as the writer of its answers.</summary>
        public IReadOnlyDictionary<Guid, string> Names => names ??= new Dictionary<Guid, string>(users.ToDictionary(u => u.Id, u => PersonName.Of(u)))
        {
            [Actor.AssistantId] = assistantName
        };
        public List<Position> Positions => positions;
        public List<Department> Departments => departments;
        public Assignees Organization => organization;

        /// <summary>A direct message's name for the caller: its other people by name ("Can Demir, Elif Kaya"); alone, "Ayşe Kaya (you)".</summary>
        public string DirectNameOf(IEnumerable<Guid> memberIds, User caller)
        {
            var others = memberIds.Where(id => id != caller.Id).Select(id => Names.GetValueOrDefault(id, "?")).OrderBy(n => n).ToList();
            return others.Count == 0 ? Text.Of("chat.yourself", new { name = PersonName.Of(caller) }) : string.Join(", ", others);
        }

        /// <summary>The people a private channel's list reaches (nobody for the other kinds).</summary>
        public IReadOnlyList<User> ListPeopleOf(Channel channel) =>
            channel.Kind == ChannelKind.Private && channel.Assignmentid is Guid id && lists.TryGetValue(id, out var list)
                ? organization.PeopleOf(list).Where(u => !u.Isdeleted).ToList()
                : [];

        /// <summary>A private channel's list rows (empty for the other kinds).</summary>
        public IReadOnlyList<Assignee> ListOf(Channel channel) =>
            channel.Assignmentid is Guid id && lists.TryGetValue(id, out var list) ? list : [];

        /// <summary>Whether these list rows reach the person (a private channel's list being made or changed).</summary>
        public bool Reaches(IReadOnlyList<Assignee> rows, Guid userId) => organization.PeopleOf(rows).Any(u => u.Id == userId);

        /// <summary>How many people these list rows reach.</summary>
        public int CountOf(IReadOnlyList<Assignee> rows) => organization.PeopleOf(rows).Count(u => !u.Isdeleted);

        public bool IsAdmin(User user) => grants.Has(user, PermissionCodes.Admin);

        /// <summary>What the person may do in the channel; member: their own row in it (null: none).</summary>
        public ChannelRights RightsOf(Channel channel, User user, ChannelMember? member)
        {
            if (user.Isdeleted)
                return ChannelRights.None;
            var open = channel.Archivedat is null;
            switch (channel.Kind)
            {
                case ChannelKind.Public:
                    var joined = member is not null;
                    return new(true, open, joined || IsAdmin(user), joined);
                case ChannelKind.Private:
                    var reached = ListPeopleOf(channel).Any(u => u.Id == user.Id);
                    return new(reached, reached && open, reached, reached);
                case ChannelKind.Assistant:
                    var theirs = member is not null;
                    return new(theirs, theirs && open && assistantIsOn, false, theirs);
                default:
                    var inIt = member is not null;
                    return new(inIt, inIt && open, false, inIt);
            }
        }

        /// <summary>
        /// Why the person cannot write in a conversation they see, in the words the screen shows in place of the box and a
        /// message written there is refused with (null: nothing of the kind stops them): the assistant is off.
        /// </summary>
        public string? UnavailableOf(Channel channel, User user) =>
            channel.Kind == ChannelKind.Assistant && !assistantIsOn ? AssistantService.Unreachable(assistantName, IsAdmin(user)) : null;
    }
}
