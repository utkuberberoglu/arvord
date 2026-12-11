using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Chat;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Projects
{
    /// <summary>A link from a ticket to a page anywhere: its address (http or https) and the name it shows (the address when empty).</summary>
    public record AddWebLinkRequest(string? Url, string? Title);

    /// <summary>Time to log on a ticket: when the work started (UTC; null: now), how long ("1h 30m"), a note.</summary>
    public record LogWorkRequest(DateTime? StartedAt, string? Duration, string? Note);

    /// <summary>
    /// The rows that hang on a ticket besides its own columns (user decision 2026-10-30) - its labels, its links to other
    /// tickets, the time logged on it - each the ticket's own row, like its comments and files (TicketBook writes the
    /// ticket itself). The rules: a label is from the ticket's project (a new name makes it there), 20 at most; a link
    /// joins two tickets the caller can see, once per type, never a ticket to itself nor to one of an archived project; a
    /// work log is a positive duration, removed by whoever logged it or the project's administrator. Who may ask is the
    /// screen's (TicketService).
    /// </summary>
    public interface ITicketParts
    {
        Task<TicketProblem?> SetLabelsAsync(Project project, Guid ticketId, IReadOnlyList<string>? names);
        Task<TicketProblem?> AddLinkAsync(Project project, Guid ticketId, Guid? typeId, string? otherKey, bool outward, User actor);
        Task<TicketProblem?> RemoveLinkAsync(Guid ticketId, Guid linkId);
        Task<TicketProblem?> LogWorkAsync(Guid ticketId, LogWorkRequest request, User actor);
        /// <summary>Removes a work log: their own (the caller has "Delete own work logs"), or anyone's with mayAll.</summary>
        Task<TicketProblem?> RemoveWorklogAsync(Guid ticketId, Guid worklogId, User actor, bool mayAll);
        /// <summary>The ticket's versions of one kind (Fix / Affects) - the project's, not archived unless it had them.</summary>
        Task<TicketProblem?> SetVersionsAsync(Project project, Guid ticketId, string kind, IReadOnlyList<Guid>? ids);
        /// <summary>The ticket's components: the project's.</summary>
        Task<TicketProblem?> SetComponentsAsync(Project project, Guid ticketId, IReadOnlyList<Guid>? ids);
        /// <summary>The caller's vote: given or taken back.</summary>
        Task<TicketProblem?> VoteAsync(Guid ticketId, User voter, bool vote);
        Task<TicketProblem?> AddWebLinkAsync(Guid ticketId, AddWebLinkRequest request, User actor);
        Task<TicketProblem?> RemoveWebLinkAsync(Guid ticketId, Guid linkId);
        /// <summary>A reaction to a comment: the caller's emoji, or taken back when they had it (as in the chat).</summary>
        Task<TicketProblem?> ReactAsync(Guid commentId, string? emoji, User actor);
    }

    public sealed class TicketParts(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectLabel> labelRepository,
        IGenericRepository<ProjectTicketLabel> ticketLabelRepository,
        IGenericRepository<ProjectTicketLink> linkRepository,
        IGenericRepository<TicketLinkType> linkTypeRepository,
        IGenericRepository<ProjectTicketWorklog> worklogRepository,
        IGenericRepository<ProjectVersion> versionRepository,
        IGenericRepository<ProjectTicketVersion> ticketVersionRepository,
        IGenericRepository<ProjectComponent> componentRepository,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        IGenericRepository<ProjectTicketVote> voteRepository,
        IGenericRepository<ProjectTicketWebLink> webLinkRepository,
        IGenericRepository<ProjectTicketCommentReaction> reactionRepository,
        IUnitOfWork unitOfWork) : ITicketParts
    {
        private const int MostLabels = 20;
        private const int MostOfAKind = 50;

        public async Task<TicketProblem?> SetLabelsAsync(Project project, Guid ticketId, IReadOnlyList<string>? names)
        {
            var wanted = new List<string>();
            foreach (var raw in names ?? [])
            {
                var name = raw?.Trim() ?? string.Empty;
                if (name.Length == 0 || wanted.Contains(name, StringComparer.OrdinalIgnoreCase))
                    continue;
                if (name.Length > 100)
                    return new(Text.Of("tickets.labelTooLong"));
                wanted.Add(name);
            }
            if (wanted.Count > MostLabels)
                return new(Text.Of("tickets.labelsMost", new { max = MostLabels }));
            var projectId = project.Id;
            var labels = labelRepository.Where(l => l.Projectid == projectId && !l.Isdeleted).ToList();
            var ids = new List<Guid>();
            foreach (var name in wanted)
            {
                // A name the project has not used yet becomes one of its labels.
                var label = labels.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
                if (label is null)
                {
                    label = new ProjectLabel { Id = Guid.NewGuid(), Projectid = projectId, Name = name };
                    labels.Add(label);
                    await labelRepository.AddAsync(label);
                }
                ids.Add(label.Id);
            }
            var worn = ticketLabelRepository.Where(t => t.Projectticketid == ticketId).ToList();
            foreach (var gone in worn.Where(w => !ids.Contains(w.Projectlabelid)))
                ticketLabelRepository.Delete(gone);
            foreach (var id in ids.Where(id => worn.All(w => w.Projectlabelid != id)))
                await ticketLabelRepository.AddAsync(new ProjectTicketLabel { Projectticketid = ticketId, Projectlabelid = id, Createdat = DateTime.UtcNow });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> AddLinkAsync(Project project, Guid ticketId, Guid? typeId, string? otherKey, bool outward, User actor)
        {
            if (typeId is not Guid linkTypeId || await linkTypeRepository.GetByIdAsync(linkTypeId) is not { Isdeleted: false })
                return new(Text.Of("tickets.chooseLinkType"));
            // The other ticket: by its key, in a project the caller can see (another project's too).
            if (!TicketKeys.TryParse(otherKey, out _, out _))
                return new(Text.Of("tickets.writeOtherKey"));
            if (projectAccess.FindTicket(otherKey) is not (Project otherProject, ProjectTicket otherTicket))
                return new(Text.Of("tickets.noTicketWithKey"));
            if (!projectAccess.RightsOf(await permissionResolver.LoadAsync(), actor, otherProject).CanBrowse)
                return new(Text.Of("tickets.cannotSeeOtherProject"), HttpStatusCode.Forbidden);
            if (otherProject.Isarchived)
                return new(Text.Of("tickets.otherProjectArchived"), HttpStatusCode.Forbidden);
            var other = otherTicket.Id;
            if (other == ticketId)
                return new(Text.Of("tickets.notLinkedToItself"));
            var (source, target) = outward ? (ticketId, other) : (other, ticketId);
            if (await linkRepository.AnyAsync(l => l.Sourceticketid == source && l.Targetticketid == target && l.Ticketlinktypeid == linkTypeId))
                return new(Text.Of("tickets.alreadyLinked"));
            await linkRepository.AddAsync(new ProjectTicketLink
            {
                Id = Guid.NewGuid(), Sourceticketid = source, Targetticketid = target, Ticketlinktypeid = linkTypeId,
                Actorid = actor.Id, Createdat = DateTime.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> RemoveLinkAsync(Guid ticketId, Guid linkId)
        {
            var link = linkRepository.Where(l => l.Id == linkId && (l.Sourceticketid == ticketId || l.Targetticketid == ticketId)).FirstOrDefault();
            if (link is null)
                return new(Text.Of("tickets.linkNotOnTicket"), HttpStatusCode.NotFound);
            linkRepository.Delete(link);
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> LogWorkAsync(Guid ticketId, LogWorkRequest request, User actor)
        {
            if (!TicketValues.TryMinutes(request.Duration, out var minutes))
                return new(Text.Of("tickets.timeDuration"));
            var note = request.Note?.Trim();
            if (note is { Length: > 1000 })
                return new(Text.Of("tickets.noteTooLong"));
            var started = request.StartedAt?.ToUniversalTime() ?? DateTime.UtcNow;
            if (started > DateTime.UtcNow.AddDays(1))
                return new(Text.Of("tickets.workLoggedWhenDone"));
            await worklogRepository.AddAsync(new ProjectTicketWorklog
            {
                Id = Guid.NewGuid(), Projectticketid = ticketId, Userid = actor.Id, Startedat = started, Minutes = minutes,
                Note = string.IsNullOrEmpty(note) ? null : note
            });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> RemoveWorklogAsync(Guid ticketId, Guid worklogId, User actor, bool mayAll)
        {
            var log = worklogRepository.Where(w => w.Id == worklogId && w.Projectticketid == ticketId).FirstOrDefault();
            if (log is null)
                return new(Text.Of("tickets.workLogNotOnTicket"), HttpStatusCode.NotFound);
            if (log.Userid != actor.Id && !mayAll)
                return new(Text.Of("tickets.removeOwnTimeOnly"), HttpStatusCode.Forbidden);
            worklogRepository.Delete(log);
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> SetVersionsAsync(Project project, Guid ticketId, string kind, IReadOnlyList<Guid>? ids)
        {
            var wanted = (ids ?? []).Distinct().ToList();
            if (wanted.Count > MostOfAKind)
                return new(Text.Of("tickets.versionsMost", new { max = MostOfAKind }));
            var projectId = project.Id;
            var had = ticketVersionRepository.Where(v => v.Projectticketid == ticketId && v.Kind == kind).ToList();
            // The project's versions; an archived one only stays where it was (it is not given anew).
            var allowed = versionRepository.Where(v => v.Projectid == projectId && !v.Isdeleted && wanted.Contains(v.Id))
                .Select(v => new { v.Id, v.Isarchived }).ToList();
            if (wanted.Any(id => allowed.All(a => a.Id != id)))
                return new(Text.Of("tickets.chooseProjectVersions"));
            if (allowed.Any(a => a.Isarchived && had.All(h => h.Projectversionid != a.Id)))
                return new(Text.Of("tickets.archivedVersionFull"));
            foreach (var gone in had.Where(h => !wanted.Contains(h.Projectversionid)))
                ticketVersionRepository.Delete(gone);
            foreach (var id in wanted.Where(id => had.All(h => h.Projectversionid != id)))
                await ticketVersionRepository.AddAsync(new ProjectTicketVersion { Projectticketid = ticketId, Projectversionid = id, Kind = kind, Createdat = DateTime.UtcNow });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> SetComponentsAsync(Project project, Guid ticketId, IReadOnlyList<Guid>? ids)
        {
            var wanted = (ids ?? []).Distinct().ToList();
            if (wanted.Count > MostOfAKind)
                return new(Text.Of("tickets.componentsMost", new { max = MostOfAKind }));
            var projectId = project.Id;
            var known = componentRepository.Where(c => c.Projectid == projectId && !c.Isdeleted && wanted.Contains(c.Id)).Select(c => c.Id).ToList();
            if (known.Count != wanted.Count)
                return new(Text.Of("tickets.chooseProjectComponents"));
            var had = ticketComponentRepository.Where(c => c.Projectticketid == ticketId).ToList();
            foreach (var gone in had.Where(h => !wanted.Contains(h.Projectcomponentid)))
                ticketComponentRepository.Delete(gone);
            foreach (var id in wanted.Where(id => had.All(h => h.Projectcomponentid != id)))
                await ticketComponentRepository.AddAsync(new ProjectTicketComponent { Projectticketid = ticketId, Projectcomponentid = id, Createdat = DateTime.UtcNow });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> VoteAsync(Guid ticketId, User voter, bool vote)
        {
            var voterId = voter.Id;
            var row = voteRepository.Where(v => v.Projectticketid == ticketId && v.Userid == voterId).FirstOrDefault();
            if (vote && row is null)
                await voteRepository.AddAsync(new ProjectTicketVote { Projectticketid = ticketId, Userid = voterId, Createdat = DateTime.UtcNow });
            else if (!vote && row is not null)
                voteRepository.Delete(row);
            else
                return null; // as asked already
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> AddWebLinkAsync(Guid ticketId, AddWebLinkRequest request, User actor)
        {
            var url = request.Url?.Trim() ?? string.Empty;
            if (url.Length > 2000 || !Uri.TryCreate(url, UriKind.Absolute, out var address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
                return new(Text.Of("tickets.pageAddress"));
            var title = request.Title?.Trim();
            if (string.IsNullOrEmpty(title))
                title = url.Length > 255 ? url[..255] : url;
            if (title.Length > 255)
                return new(Text.Of("tickets.linkNameTooLong"));
            if (webLinkRepository.Where(l => l.Projectticketid == ticketId).Count() >= MostOfAKind)
                return new(Text.Of("tickets.webLinksMost", new { max = MostOfAKind }));
            await webLinkRepository.AddAsync(new ProjectTicketWebLink
            {
                Id = Guid.NewGuid(), Projectticketid = ticketId, Url = url, Title = title, Actorid = actor.Id, Createdat = DateTime.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> RemoveWebLinkAsync(Guid ticketId, Guid linkId)
        {
            var link = webLinkRepository.Where(l => l.Id == linkId && l.Projectticketid == ticketId).FirstOrDefault();
            if (link is null)
                return new(Text.Of("tickets.linkNotOnTicket"), HttpStatusCode.NotFound);
            webLinkRepository.Delete(link);
            await unitOfWork.SaveChangesAsync();
            return null;
        }

        public async Task<TicketProblem?> ReactAsync(Guid commentId, string? emoji, User actor)
        {
            if (MessageText.EmojiOf(emoji) is not string clean)
                return new(Text.Of("tickets.reactionOneEmoji"));
            var userId = actor.Id;
            var had = reactionRepository.Where(r => r.Projectticketcommentid == commentId && r.Userid == userId && r.Emoji == clean).FirstOrDefault();
            if (had is not null)
                reactionRepository.Delete(had);
            else
                await reactionRepository.AddAsync(new ProjectTicketCommentReaction { Projectticketcommentid = commentId, Userid = userId, Emoji = clean, Createdat = DateTime.UtcNow });
            await unitOfWork.SaveChangesAsync();
            return null;
        }
    }
}
