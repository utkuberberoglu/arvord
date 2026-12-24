using App.Application.Contracts.Persistence;
using App.Application.Features.Chat;
using App.Application.Features.Projects;
using App.Application.Features.Push;
using App.Application.Features.Realtime;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Notifications
{
    /// <summary>
    /// One notification as the screen shows it: what (Kind: Assigned, Mentioned, Commented, Moved, Changed), when, by whom, on
    /// which ticket (and comment, to open it there); Text: the start of the comment or description as people read it - a move's
    /// "To Do → In Review", a change's fields ("Priority, Due date").
    /// </summary>
    public record NotificationDto
    {
        public string Id { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public DateTime At { get; set; }
        /// <summary>Who did it (their avatar, with their picture).</summary>
        public Guid ActorId { get; set; }
        public string ActorName { get; set; } = string.Empty;
        /// <summary>ERP-12.</summary>
        public string TicketKey { get; set; } = string.Empty;
        public string TicketTitle { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public Guid? CommentId { get; set; }
        public string? Text { get; set; }
        /// <summary>After the moment the person last opened their notifications.</summary>
        public bool IsUnread { get; set; }
    }

    /// <summary>A page of the person's notifications, the latest first; HasOlder: there are older ones (ask before the last one's At).</summary>
    public record NotificationsDto
    {
        public List<NotificationDto> Items { get; set; } = new();
        public bool HasOlder { get; set; }
    }

    /// <summary>The menu's Notifications badge: how many are unread (counted up to a hundred), and the latest of them.</summary>
    public record NotificationBadgeDto
    {
        public int Count { get; set; }
        public NotificationDto? Latest { get; set; }
    }

    public interface INotificationService
    {
        /// <summary>The person's notifications, the latest first; before: the ones older than that moment.</summary>
        Task<ServiceResult<NotificationsDto>> GetAsync(DateTime? before);

        Task<ServiceResult<NotificationBadgeDto>> BadgeAsync();

        /// <summary>The person has seen their notifications (they opened them): the ones until now are read.</summary>
        Task<ServiceResult<NotificationBadgeDto>> ReadAsync();

        /// <summary>The person's latest notification about a ticket: what a phone shows for its push (PushNotes.NewNotice).</summary>
        Task<ServiceResult<NotificationDto>> TicketAsync(Guid ticketId);
    }

    /// <summary>
    /// The notifications' panel (on every page, not a page of its own) and the menu's badge (user decision 2026-10-27).
    /// What a person's notifications are is
    /// TicketNotices's (worked out from the tickets' rows); here they are given their words' parts and the person's read
    /// time (NotificationReads: one moment - opening the panel reads them all).
    /// </summary>
    public sealed class NotificationService(
        IProjectAccess projectAccess,
        ITicketNotices notices,
        IRealtime realtime,
        IPush push,
        IUserRepository userRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<NotificationRead> readRepository,
        IUnitOfWork unitOfWork,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketField> fieldRepository) : INotificationService
    {
        private const int PageSize = 30;
        // The badge counts this many at most (the menu shows "99+").
        private const int CountUpTo = 100;
        // The text shown: the start of it.
        private const int TextLength = 200;
        private static string ChooseWho => Text.Of("common.signIn");

        public async Task<ServiceResult<NotificationsDto>> GetAsync(DateTime? before)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<NotificationsDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var found = await notices.OfAsync(user, before, null, PageSize + 1);
            var readAt = ReadAtOf(user.Id);
            return ServiceResult<NotificationsDto>.Success(new NotificationsDto
            {
                Items = Shown(found.Take(PageSize).ToList(), readAt),
                HasOlder = found.Count > PageSize
            });
        }

        public async Task<ServiceResult<NotificationBadgeDto>> BadgeAsync()
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<NotificationBadgeDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            return ServiceResult<NotificationBadgeDto>.Success(await BadgeOfAsync(user));
        }

        public async Task<ServiceResult<NotificationBadgeDto>> ReadAsync()
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<NotificationBadgeDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var row = await readRepository.GetByIdAsync(user.Id);
            if (row is null)
                await readRepository.AddAsync(new NotificationRead { Userid = user.Id, Readat = DateTime.UtcNow });
            else
            {
                row.Readat = DateTime.UtcNow;
                readRepository.Update(row);
            }
            await unitOfWork.SaveChangesAsync();
            realtime.Send([user.Id], new RealtimeEvent(NoticeNews.Read, new { }));
            push.Tell([user.Id], PushNotes.ReadNotices());
            return ServiceResult<NotificationBadgeDto>.Success(await BadgeOfAsync(user));
        }

        public async Task<ServiceResult<NotificationDto>> TicketAsync(Guid ticketId)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<NotificationDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var latest = (await notices.OfAsync(user, null, null, PageSize)).FirstOrDefault(n => n.TicketId == ticketId);
            return latest is null
                ? ServiceResult<NotificationDto>.Fail(Text.Of("notifications.noneAboutTicket"), HttpStatusCode.NotFound)
                : ServiceResult<NotificationDto>.Success(Shown([latest], ReadAtOf(user.Id))[0]);
        }

        private async Task<NotificationBadgeDto> BadgeOfAsync(User user)
        {
            var readAt = ReadAtOf(user.Id);
            var unread = await notices.OfAsync(user, null, readAt, CountUpTo);
            return new NotificationBadgeDto
            {
                Count = unread.Count,
                Latest = unread.Count == 0 ? null : Shown([unread[0]], readAt)[0]
            };
        }

        // Never opened: everything is unread.
        private DateTime? ReadAtOf(Guid userId) =>
            readRepository.Where(r => r.Userid == userId).Select(r => (DateTime?)r.Readat).FirstOrDefault();

        private List<NotificationDto> Shown(List<TicketNotice> found, DateTime? readAt)
        {
            if (found.Count == 0)
                return [];
            var ticketIds = found.Select(n => n.TicketId).Distinct().ToList();
            var tickets = ticketRepository.Where(t => ticketIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Number, t.Title, t.Projectid }).ToList().ToDictionary(t => t.Id);
            var projectIds = tickets.Values.Select(t => t.Projectid).Distinct().ToList();
            var projects = projectRepository.Where(p => projectIds.Contains(p.Id)).ToList().ToDictionary(p => p.Id);
            var names = userRepository.Where(u => true).Select(u => new { u.Id, u.Firstname, u.Lastname }).ToList()
                .ToDictionary(u => u.Id, u => PersonName.Of(u.Firstname, u.Lastname));
            var said = Changes(found);
            return found.Where(n => tickets.ContainsKey(n.TicketId)).Select(n =>
            {
                var ticket = tickets[n.TicketId];
                var project = projects[ticket.Projectid];
                return new NotificationDto
                {
                    Id = n.Id,
                    Kind = n.Kind.ToString(),
                    At = n.At,
                    ActorId = n.ActorId,
                    ActorName = names.GetValueOrDefault(n.ActorId, Text.Of("notifications.someone")),
                    TicketKey = TicketKeys.Of(project.Code, ticket.Number),
                    TicketTitle = ticket.Title,
                    ProjectName = project.Name,
                    CommentId = n.CommentId,
                    Text = n.Kind is NoticeKind.Moved or NoticeKind.Changed ? said(n) : Start(n.Text, names),
                    IsUnread = readAt is null || n.At > readAt
                };
            }).ToList();
        }

        // A move's statuses and a change's fields in words: a custom field by its name, a column by its label (TicketColumns).
        private Func<TicketNotice, string?> Changes(List<TicketNotice> found)
        {
            var statusIds = found.SelectMany(n => new[] { n.FromStatusId, n.ToStatusId }).OfType<Guid>().Distinct().ToList();
            var statuses = statusIds.Count == 0 ? [] : statusRepository.Where(s => statusIds.Contains(s.Id)).Select(s => new { s.Id, s.Name }).ToList()
                .ToDictionary(s => s.Id, s => s.Name);
            var fieldIds = found.SelectMany(n => n.Fields ?? []).Select(f => Guid.TryParse(f, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();
            var fields = fieldIds.Count == 0 ? [] : fieldRepository.Where(f => fieldIds.Contains(f.Id)).Select(f => new { f.Id, f.Name }).ToList()
                .ToDictionary(f => f.Id, f => f.Name);
            string Field(string column) => Guid.TryParse(column, out var id) ? fields.GetValueOrDefault(id, column) : TicketColumns.LabelOf(column);
            return n => n.Kind == NoticeKind.Moved
                ? $"{statuses.GetValueOrDefault(n.FromStatusId ?? Guid.Empty, string.Empty)} → {statuses.GetValueOrDefault(n.ToStatusId ?? Guid.Empty, string.Empty)}"
                : string.Join(", ", (n.Fields ?? []).Select(Field).Distinct());
        }

        private static string? Start(string? text, IReadOnlyDictionary<Guid, string> names)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            // A ticket's text is rich text: its words on one line.
            var plain = string.Join(' ', App.Application.Features.Projects.RichText.PlainOf(text, names).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return plain.Length > TextLength ? plain[..(TextLength - 1)] + "…" : plain;
        }
    }
}
