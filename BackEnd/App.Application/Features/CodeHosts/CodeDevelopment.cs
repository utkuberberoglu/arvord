using App.Application.Contracts.Persistence;
using App.Domain.Entities;

namespace App.Application.Features.CodeHosts
{
    /// <summary>A commit, branch or pull / merge request as a ticket shows it (CodeItem's values; Kind CodeItemKinds, State CodeRequestStates).</summary>
    public record CodeItemDto
    {
        public string Kind { get; set; } = string.Empty;
        public string Repository { get; set; } = string.Empty;
        public string Ref { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string Url { get; set; } = string.Empty;
        public string? Author { get; set; }
        public string? State { get; set; }
        public string? SourceBranch { get; set; }
        public string? TargetBranch { get; set; }
        public DateTime At { get; set; }
    }

    /// <summary>A ticket's development: its requests and branches, its latest commits (CommitsShown at most) and how many there are.</summary>
    public record TicketDevelopmentDto
    {
        public List<CodeItemDto> Requests { get; set; } = [];
        public List<CodeItemDto> Branches { get; set; } = [];
        public List<CodeItemDto> Commits { get; set; } = [];
        public int CommitCount { get; set; }
    }

    /// <summary>A version's development, summed over its tickets (each commit, branch and request once).</summary>
    public record VersionDevelopmentDto
    {
        public int Commits { get; set; }
        public int Branches { get; set; }
        public int OpenRequests { get; set; }
        public int MergedRequests { get; set; }
        public int ClosedRequests { get; set; }
    }

    public interface ICodeDevelopment
    {
        /// <summary>The ticket's development; null when no commit, branch or request names it.</summary>
        TicketDevelopmentDto? OfTicket(Guid ticketId);

        /// <summary>The tickets' development summed (a version's); null when none names any of them.</summary>
        VersionDevelopmentDto? OfTickets(IReadOnlyCollection<Guid> ticketIds);
    }

    /// <summary>What the code host told of a ticket or a version's tickets (CodeHostService writes it): the one reading of it.</summary>
    public sealed class CodeDevelopment(IGenericRepository<CodeItem> itemRepository, IGenericRepository<ProjectTicketCodeItem> linkRepository) : ICodeDevelopment
    {
        /// <summary>The ticket page lists the latest commits only; the rest are counted.</summary>
        public const int CommitsShown = 20;

        public TicketDevelopmentDto? OfTicket(Guid ticketId)
        {
            var items = (from l in linkRepository.Where(l => l.Projectticketid == ticketId)
                         join i in itemRepository.Where(i => true) on l.Codeitemid equals i.Id
                         select i).ToList();
            if (items.Count == 0)
                return null;
            List<CodeItemDto> Of(string kind) => items.Where(i => i.Kind == kind).OrderByDescending(i => i.At).Select(Dto).ToList();
            var commits = Of(CodeItemKinds.Commit);
            return new TicketDevelopmentDto
            {
                Requests = Of(CodeItemKinds.Request),
                Branches = Of(CodeItemKinds.Branch),
                Commits = commits.Take(CommitsShown).ToList(),
                CommitCount = commits.Count
            };
        }

        public VersionDevelopmentDto? OfTickets(IReadOnlyCollection<Guid> ticketIds)
        {
            if (ticketIds.Count == 0)
                return null;
            var ids = ticketIds.ToList();
            var items = (from l in linkRepository.Where(l => ids.Contains(l.Projectticketid))
                         join i in itemRepository.Where(i => true) on l.Codeitemid equals i.Id
                         select new { i.Id, i.Kind, i.State }).ToList().DistinctBy(i => i.Id).ToList();
            if (items.Count == 0)
                return null;
            int Requests(string state) => items.Count(i => i.Kind == CodeItemKinds.Request && i.State == state);
            return new VersionDevelopmentDto
            {
                Commits = items.Count(i => i.Kind == CodeItemKinds.Commit),
                Branches = items.Count(i => i.Kind == CodeItemKinds.Branch),
                OpenRequests = Requests(CodeRequestStates.Open),
                MergedRequests = Requests(CodeRequestStates.Merged),
                ClosedRequests = Requests(CodeRequestStates.Closed)
            };
        }

        private static CodeItemDto Dto(CodeItem i) => new()
        {
            Kind = i.Kind,
            Repository = i.Repository,
            Ref = i.Ref,
            Title = i.Title,
            Url = i.Url,
            Author = i.Author,
            State = i.State,
            SourceBranch = i.Sourcebranch,
            TargetBranch = i.Targetbranch,
            At = i.At
        };
    }
}
