using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Caching;
using App.Application.Features.Projects;
using App.Application.Features.Push;
using App.Application.Features.Realtime;
using App.Domain.Entities;

namespace App.Application.Features.Notifications
{
    /// <summary>What a notification is about (the screens word it: notices.ts).</summary>
    public enum NoticeKind
    {
        /// <summary>Someone else gave the person the ticket (or opened it for them).</summary>
        Assigned,
        /// <summary>Someone mentioned them in the ticket's description or in a comment.</summary>
        Mentioned,
        /// <summary>Someone commented on a ticket that is theirs (they reported it, have it, watch it, or commented on it before).</summary>
        Commented,
        /// <summary>Someone moved a ticket that is theirs to another status (2026-12-10), or into a status whose list names them.</summary>
        Moved,
        /// <summary>Someone changed a ticket that is theirs (2026-12-10): its fields (Fields).</summary>
        Changed
    }

    /// <summary>
    /// One notification as the rules find it: what, when, by whom, on which ticket (and comment); Text: the comment's or
    /// the description's text as written (mentions as &lt;@Id&gt;). Id is stable: the row it comes from. A move: the status it left
    /// and the one it went to; a change: the columns it changed (TicketColumns, a custom field by its Id).
    /// </summary>
    public sealed record TicketNotice(string Id, NoticeKind Kind, DateTime At, Guid ActorId, Guid TicketId, Guid? CommentId, string? Text,
        Guid? FromStatusId = null, Guid? ToStatusId = null, IReadOnlyList<string>? Fields = null);

    /// <summary>The notifications' news (IRealtime): only that there is something; the screen asks the API what.</summary>
    public static class NoticeNews
    {
        /// <summary>{ ticketId }: a new notification for the person.</summary>
        public const string Notice = "notice";
        /// <summary>{}: the person read their notifications (another tab: the badge goes).</summary>
        public const string Read = "notice.read";
    }

    /// <summary>
    /// Who hears about a ticket, and when (user decision 2026-10-27) - the one place for it, for the live notification
    /// as it happens and for the inbox worked out afterwards (nothing is stored but the mentions and a read time):
    /// the person given a ticket by someone else; the people a description or a comment mentions; on a comment, the
    /// ticket's people - who reported it, who has it, who watches it, who commented on it before - unless the comment mentions them
    /// (then that is their notification). A change of the ticket (owner, 2026-12-10: each saved change of its history): who reported
    /// it, who has it, who watches it - moved to another status, or its fields changed -, and a move also the people of the new
    /// status's list (TicketStatus.Notifyassignmentid); not the one it gave the ticket to (their notification is Assigned) nor the
    /// people it newly mentions (Mentioned). Never the one who did it, never someone who cannot see the project.
    /// </summary>
    public interface ITicketNotices
    {
        /// <summary>The ticket's assignee changed: the one who has it now hears it.</summary>
        Task AssignedAsync(Guid ticketId, User actor);

        /// <summary>These people were mentioned for the first time in the ticket's description or a comment.</summary>
        Task MentionedAsync(Guid ticketId, IReadOnlyCollection<Guid> people, User actor);

        /// <summary>A new comment: the people it mentions (new in it) and the ticket's people hear it.</summary>
        Task CommentedAsync(Guid ticketId, Guid commentId, IReadOnlyCollection<Guid> mentioned, User actor);

        /// <summary>A change of the ticket was saved (TicketBook, after its commit): its people hear it.</summary>
        Task ChangedAsync(Guid ticketId, Guid changeId, User actor);

        /// <summary>The person's notifications, the latest first: older than before, newer than after, at most take.</summary>
        Task<List<TicketNotice>> OfAsync(User user, DateTime? before, DateTime? after, int take);
    }

    public sealed class TicketNotices(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IRealtime realtime,
        IPush push,
        IUserRepository userRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectTicketComment> commentRepository,
        IGenericRepository<ProjectTicketChange> changeRepository,
        IGenericRepository<ProjectTicketMention> mentionRepository,
        IGenericRepository<Assignee> assigneeRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IOrganizationRows organization) : ITicketNotices
    {
        // How many recent moves are looked at for the statuses whose lists name the person (their new status is worked out).
        private const int MovesLookedAt = 500;

        public async Task ChangedAsync(Guid ticketId, Guid changeId, User actor)
        {
            var change = changeRepository.Where(c => c.Id == changeId)
                .Select(c => new { c.Oldstatusid, Fields = c.Items.Select(i => i.Field).ToList() }).FirstOrDefault();
            var ticket = ticketRepository.Where(t => t.Id == ticketId)
                .Select(t => new { t.Reporteruserid, t.Owneruserid, t.Watchassignmentid, t.Ticketstatusid }).FirstOrDefault();
            if (change is null || ticket is null)
                return; // not saved after all
            var people = new List<Guid> { ticket.Reporteruserid };
            if (ticket.Owneruserid is Guid owner)
                people.Add(owner);
            people.AddRange(WatchersOf(ticket.Watchassignmentid));
            // A move: the new status's list too (the ticket is in it now).
            if (change.Oldstatusid is not null)
                people.AddRange(await StatusListAsync(ticket.Ticketstatusid));
            // Given the ticket by it: Assigned is theirs. Newly mentioned by it: Mentioned is theirs.
            var givenTo = change.Fields.Contains(TicketColumns.Owner) ? ticket.Owneruserid : null;
            var mentioned = mentionRepository.Where(m => m.Projectticketchangeid == changeId).Select(m => m.Userid).ToList();
            await TellAsync(ticketId, people.Where(p => p != givenTo).Except(mentioned).ToList(), actor);
        }

        // A ticket's watchers (people only: user decision 2026-10-30).
        private List<Guid> WatchersOf(Guid? watchList) =>
            watchList is Guid list
                ? assigneeRepository.Where(a => a.Assignmentid == list && a.Userid != null && !a.Isexcluded).Select(a => a.Userid!.Value).ToList()
                : [];

        // The people a status's list reaches (people, positions, departments; a denied row winning).
        private async Task<IEnumerable<Guid>> StatusListAsync(Guid statusId)
        {
            var list = statusRepository.Where(s => s.Id == statusId).Select(s => s.Notifyassignmentid).FirstOrDefault();
            if (list is not Guid listId)
                return [];
            var rows = assigneeRepository.Where(a => a.Assignmentid == listId).ToList();
            var org = await organization.GetAsync();
            return Assignees.OrganizationOnly(org.Users, org.Positions, org.Departments).PeopleOf(rows).Select(u => u.Id);
        }

        // The statuses whose lists reach the person.
        private async Task<HashSet<Guid>> StatusesNamingAsync(Guid person)
        {
            var listed = statusRepository.Where(s => s.Notifyassignmentid != null).Select(s => new { s.Id, List = s.Notifyassignmentid!.Value }).ToList();
            if (listed.Count == 0)
                return [];
            var lists = listed.Select(s => s.List).Distinct().ToList();
            var rows = assigneeRepository.Where(a => lists.Contains(a.Assignmentid)).ToList().ToLookup(a => a.Assignmentid);
            var org = await organization.GetAsync();
            var assignees = Assignees.OrganizationOnly(org.Users, org.Positions, org.Departments);
            return listed.Where(s => assignees.PeopleOf(rows[s.List].ToList()).Any(u => u.Id == person)).Select(s => s.Id).ToHashSet();
        }

        public async Task AssignedAsync(Guid ticketId, User actor)
        {
            var owner = ticketRepository.Where(t => t.Id == ticketId).Select(t => t.Owneruserid).FirstOrDefault();
            if (owner is Guid id)
                await TellAsync(ticketId, [id], actor);
        }

        public Task MentionedAsync(Guid ticketId, IReadOnlyCollection<Guid> people, User actor) => TellAsync(ticketId, people, actor);

        public async Task CommentedAsync(Guid ticketId, Guid commentId, IReadOnlyCollection<Guid> mentioned, User actor)
        {
            await TellAsync(ticketId, mentioned, actor);
            var ticket = ticketRepository.Where(t => t.Id == ticketId).Select(t => new { t.Reporteruserid, t.Owneruserid, t.Watchassignmentid }).FirstOrDefault();
            var at = commentRepository.Where(c => c.Id == commentId).Select(c => (DateTime?)c.Createdat).FirstOrDefault();
            if (ticket is null || at is null)
                return;
            var people = commentRepository.Where(c => c.Projectticketid == ticketId && c.Id != commentId && !c.Isdeleted && c.Createdat <= at)
                .Select(c => c.Actorid).Distinct().ToList();
            people.Add(ticket.Reporteruserid);
            if (ticket.Owneruserid is Guid owner)
                people.Add(owner);
            // Its watchers (people only: user decision 2026-10-30).
            if (ticket.Watchassignmentid is Guid list)
                people.AddRange(assigneeRepository.Where(a => a.Assignmentid == list && a.Userid != null && !a.Isexcluded).Select(a => a.Userid!.Value).ToList());
            await TellAsync(ticketId, people.Except(mentioned).ToList(), actor);
        }

        public async Task<List<TicketNotice>> OfAsync(User user, DateTime? before, DateTime? after, int take)
        {
            var me = user.Id;
            var grants = await permissionResolver.LoadAsync();
            var projects = projectRepository.Where(p => !p.Isdeleted).ToList()
                .Where(p => projectAccess.RightsOf(grants, user, p).CanBrowse).Select(p => p.Id).ToList();
            if (projects.Count == 0 || take <= 0)
                return [];
            bool InRange(DateTime at) => (before is null || at < before) && (after is null || at > after);
            var notices = new List<TicketNotice>();

            // Given to them: the tickets that are theirs now, by the last change of the assignee - or opened so.
            var owned = ticketRepository.Where(t => t.Owneruserid == me && !t.Isdeleted && projects.Contains(t.Projectid))
                .Select(t => new { t.Id, t.Reporteruserid, t.Createdat }).ToList();
            var ownedIds = owned.Select(t => t.Id).ToList();
            var given = changeRepository
                .Where(c => ownedIds.Contains(c.Projectticketid) && c.Items.Any(i => i.Field == TicketColumns.Owner))
                .Select(c => new { c.Id, c.Projectticketid, c.Number, c.Actorid, c.Createdat }).ToList()
                .GroupBy(c => c.Projectticketid).ToDictionary(g => g.Key, g => g.MaxBy(c => c.Number)!);
            foreach (var ticket in owned)
            {
                var (id, at, by) = given.TryGetValue(ticket.Id, out var last)
                    ? ($"assigned:{last.Id}", last.Createdat, last.Actorid)
                    : ($"assigned:{ticket.Id}", ticket.Createdat, ticket.Reporteruserid);
                if (by != me && InRange(at))
                    notices.Add(new TicketNotice(id, NoticeKind.Assigned, at, by, ticket.Id, null, null));
            }

            // Mentioned: by the comment's writer, or by whoever changed the description to it (opened with it: the reporter).
            var mentionRows = mentionRepository
                .Where(m => m.Userid == me && !m.Ticket!.Isdeleted && projects.Contains(m.Ticket.Projectid)
                    && (m.Projectticketcommentid == null || !m.Comment!.Isdeleted));
            // The range in the database (performance review, 2026-10-29: the badge used to read every mention ever): a
            // mention's time is its comment's, else its description change's, else the ticket's opening - as below.
            if (after is DateTime since)
                mentionRows = mentionRows.Where(m =>
                    (m.Projectticketcommentid != null && m.Comment!.Createdat > since)
                    || (m.Projectticketcommentid == null && m.Projectticketchangeid != null && m.Change!.Createdat > since)
                    || (m.Projectticketcommentid == null && m.Projectticketchangeid == null && m.Ticket!.Createdat > since));
            if (before is DateTime until)
                mentionRows = mentionRows.Where(m =>
                    (m.Projectticketcommentid != null && m.Comment!.Createdat < until)
                    || (m.Projectticketcommentid == null && m.Projectticketchangeid != null && m.Change!.Createdat < until)
                    || (m.Projectticketcommentid == null && m.Projectticketchangeid == null && m.Ticket!.Createdat < until));
            var mentions = mentionRows
                .Select(m => new
                {
                    m.Id,
                    m.Projectticketid,
                    m.Projectticketcommentid,
                    CommentBy = m.Comment != null ? m.Comment.Actorid : (Guid?)null,
                    CommentAt = m.Comment != null ? m.Comment.Createdat : (DateTime?)null,
                    CommentText = m.Comment != null ? m.Comment.Body : null,
                    ChangeBy = m.Change != null ? m.Change.Actorid : (Guid?)null,
                    ChangeAt = m.Change != null ? m.Change.Createdat : (DateTime?)null,
                    Reporter = m.Ticket!.Reporteruserid,
                    Opened = m.Ticket.Createdat,
                    m.Ticket.Description
                })
                .ToList();
            foreach (var mention in mentions)
            {
                var inComment = mention.Projectticketcommentid is not null;
                var by = inComment ? mention.CommentBy!.Value : mention.ChangeBy ?? mention.Reporter;
                var at = inComment ? mention.CommentAt!.Value : mention.ChangeAt ?? mention.Opened;
                if (by != me && InRange(at))
                    notices.Add(new TicketNotice($"mentioned:{mention.Id}", NoticeKind.Mentioned, at, by, mention.Projectticketid,
                        mention.Projectticketcommentid, inComment ? mention.CommentText : mention.Description));
            }

            // Commented on a ticket of theirs (or one they watch); a comment that mentions them is their mention instead.
            var mentionedIn = mentions.Where(m => m.Projectticketcommentid is not null).Select(m => m.Projectticketcommentid!.Value).ToHashSet();
            var watching = assigneeRepository.Where(a => a.Userid == me && !a.Isexcluded);
            var comments = commentRepository.Where(c => !c.Isdeleted && c.Actorid != me && !c.Ticket!.Isdeleted && projects.Contains(c.Ticket.Projectid)
                && (c.Ticket.Reporteruserid == me || c.Ticket.Owneruserid == me
                    || watching.Any(a => a.Assignmentid == c.Ticket.Watchassignmentid)
                    || c.Ticket.Comments.Any(mine => mine.Actorid == me && !mine.Isdeleted && mine.Createdat <= c.Createdat)));
            if (before is DateTime older)
                comments = comments.Where(c => c.Createdat < older);
            if (after is DateTime newer)
                comments = comments.Where(c => c.Createdat > newer);
            var rows = comments.OrderByDescending(c => c.Createdat).Take(take + mentionedIn.Count)
                .Select(c => new { c.Id, c.Projectticketid, c.Actorid, c.Createdat, c.Body }).ToList();
            foreach (var comment in rows.Where(c => !mentionedIn.Contains(c.Id)))
                notices.Add(new TicketNotice($"commented:{comment.Id}", NoticeKind.Commented, comment.Createdat, comment.Actorid,
                    comment.Projectticketid, comment.Id, comment.Body));

            notices.AddRange(await ChangesAsync(me, projects, watching, before, after, take));

            return notices.OrderByDescending(n => n.At).ThenBy(n => n.Id, StringComparer.Ordinal).Take(take).ToList();
        }

        // Changed or moved by someone else (2026-12-10): a ticket they reported, have or watch; a move also into a status whose list
        // names them. Not a change that gave them the ticket they have (Assigned is theirs), nor one that mentions them (Mentioned).
        // A change keeps only the status it left: the one it went to is the next move's left status, or the ticket's status now.
        private async Task<List<TicketNotice>> ChangesAsync(Guid me, List<Guid> projects, IQueryable<Assignee> watching, DateTime? before, DateTime? after, int take)
        {
            IQueryable<ProjectTicketChange> InRange(IQueryable<ProjectTicketChange> rows)
            {
                rows = rows.Where(c => c.Actorid != me && !c.Ticket!.Isdeleted && projects.Contains(c.Ticket.Projectid));
                if (before is DateTime older)
                    rows = rows.Where(c => c.Createdat < older);
                if (after is DateTime newer)
                    rows = rows.Where(c => c.Createdat > newer);
                return rows;
            }
            var theirs = InRange(changeRepository.Where(c => c.Ticket!.Reporteruserid == me || c.Ticket.Owneruserid == me
                    || watching.Any(a => a.Assignmentid == c.Ticket.Watchassignmentid)))
                .OrderByDescending(c => c.Createdat).Take(take * 2 + 20)
                .Select(c => new { c.Id, c.Projectticketid, c.Number, c.Actorid, c.Createdat, c.Oldstatusid, Owner = c.Ticket!.Owneruserid, Fields = c.Items.Select(i => i.Field).ToList() })
                .ToList();
            var naming = await StatusesNamingAsync(me);
            var listed = naming.Count == 0 ? []
                : InRange(changeRepository.Where(c => c.Oldstatusid != null)).OrderByDescending(c => c.Createdat).Take(MovesLookedAt)
                    .Select(c => new { c.Id, c.Projectticketid, c.Number, c.Actorid, c.Createdat, c.Oldstatusid, Owner = c.Ticket!.Owneruserid, Fields = c.Items.Select(i => i.Field).ToList() })
                    .ToList();
            var mentionsMe = mentionRepository.Where(m => m.Userid == me && m.Projectticketchangeid != null).Select(m => m.Projectticketchangeid!.Value).ToHashSet();

            // Where each move went.
            var moved = theirs.Concat(listed).Where(c => c.Oldstatusid != null).Select(c => c.Projectticketid).Distinct().ToList();
            var moves = moved.Count == 0 ? Array.Empty<(Guid Ticket, int Number, Guid Left)>().ToLookup(m => m.Ticket)
                : changeRepository.Where(c => moved.Contains(c.Projectticketid) && c.Oldstatusid != null)
                    .Select(c => new { c.Projectticketid, c.Number, c.Oldstatusid }).ToList()
                    .Select(c => (Ticket: c.Projectticketid, c.Number, Left: c.Oldstatusid!.Value)).ToLookup(m => m.Ticket);
            var now = moved.Count == 0 ? [] : ticketRepository.Where(t => moved.Contains(t.Id)).Select(t => new { t.Id, t.Ticketstatusid }).ToList()
                .ToDictionary(t => t.Id, t => t.Ticketstatusid);
            Guid WentTo(Guid ticket, int number) =>
                moves[ticket].Where(m => m.Number > number).OrderBy(m => m.Number).Select(m => m.Left).FirstOrDefault() is Guid next && next != Guid.Empty
                    ? next : now.GetValueOrDefault(ticket);

            var found = new List<TicketNotice>();
            var seen = new HashSet<Guid>();
            foreach (var c in theirs)
            {
                if ((c.Owner == me && c.Fields.Contains(TicketColumns.Owner)) || mentionsMe.Contains(c.Id) || !seen.Add(c.Id))
                    continue;
                found.Add(c.Oldstatusid is Guid left
                    ? new TicketNotice($"changed:{c.Id}", NoticeKind.Moved, c.Createdat, c.Actorid, c.Projectticketid, null, null, left, WentTo(c.Projectticketid, c.Number), c.Fields)
                    : new TicketNotice($"changed:{c.Id}", NoticeKind.Changed, c.Createdat, c.Actorid, c.Projectticketid, null, null, Fields: c.Fields));
            }
            foreach (var c in listed)
            {
                var to = WentTo(c.Projectticketid, c.Number);
                if (naming.Contains(to) && !mentionsMe.Contains(c.Id) && seen.Add(c.Id))
                    found.Add(new TicketNotice($"changed:{c.Id}", NoticeKind.Moved, c.Createdat, c.Actorid, c.Projectticketid, null, null, c.Oldstatusid, to, c.Fields));
            }
            return found;
        }

        // The live notification: to these people, but not the one who did it nor anyone who cannot see the project.
        private async Task TellAsync(Guid ticketId, IEnumerable<Guid> people, User actor)
        {
            var told = people.Where(id => id != actor.Id).Distinct().ToList();
            if (told.Count == 0)
                return;
            var projectId = ticketRepository.Where(t => t.Id == ticketId).Select(t => (Guid?)t.Projectid).FirstOrDefault();
            var project = projectId is Guid id ? await projectRepository.GetByIdAsync(id) : null;
            if (project is null)
                return;
            var grants = await permissionResolver.LoadAsync();
            var users = userRepository.Where(u => told.Contains(u.Id) && !u.Isdeleted).ToList();
            var seeing = users.Where(u => projectAccess.RightsOf(grants, u, project).CanBrowse).Select(u => u.Id).ToList();
            if (seeing.Count == 0)
                return;
            realtime.Send(seeing, new RealtimeEvent(NoticeNews.Notice, new { ticketId }));
            push.Tell(seeing, PushNotes.NewNotice(ticketId));
        }
    }
}
