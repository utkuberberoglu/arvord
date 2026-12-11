using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.Projects;
using App.Application.Features.Versions;
using App.Domain.Entities;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace App.Application.Features.Search
{
    // ---- The search screen's one call -----------------------------------------------------------

    public record SearchResultDto
    {
        /// <summary>False when the database cannot search (no full-text index); Message says why.</summary>
        public bool Available { get; set; }
        public string? Message { get; set; }
        public List<SearchHitDto> Hits { get; set; } = new();
        /// <summary>There is a next page.</summary>
        public bool HasMore { get; set; }
        public int Page { get; set; }
        /// <summary>The processes to narrow the search to (the filter's choices).</summary>
        public List<SearchProcessDto> Processes { get; set; } = new();
        /// <summary>The query read as a ticket key (ERP-12; its project exists): only Tickets answers it then.</summary>
        public string? TicketKey { get; set; }
        /// <summary>
        /// The ticket that key names, when the caller can see its project; or, for words, the tickets of the caller's projects
        /// whose title, description or a comment has them (the first page only, the latest changed first).
        /// </summary>
        public List<SearchTicketDto> Tickets { get; set; } = new();
    }

    public record SearchTicketDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        /// <summary>The status's category (ToDo, InProgress, Done): its colour.</summary>
        public string Category { get; set; } = string.Empty;
    }

    public record SearchHitDto
    {
        public long RequestNumber { get; set; }
        public Guid InstanceId { get; set; }
        /// <summary>The submitted step whose values matched (null: found by its request number).</summary>
        public Guid? StepId { get; set; }
        public string WorkflowName { get; set; } = string.Empty;
        public string? StepName { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime At { get; set; }
        /// <summary>The field the words were found in, as the step's version names it, and its value.</summary>
        public string? FieldLabel { get; set; }
        public string? FieldValue { get; set; }
    }

    public record SearchProcessDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>q: words (all must appear, each as a word start), a request number or a ticket key; to: the last day included.</summary>
    public record SearchRequest(string? Q, Guid? Process, DateTime? From, DateTime? To, int Page = 0);

    // ---- The database's part: finding steps by words (SQL Server full-text today, PostgreSQL later) ----

    /// <summary>
    /// Readers null: every request (an administrator); otherwise the requests one of the readers started or acted
    /// on (the reader and the people under them in the management chain).
    /// </summary>
    public sealed record ArchiveQuery(IReadOnlyList<string> Words, Guid? ProcessId, DateTime? From, DateTime? Until, IReadOnlyCollection<Guid>? Readers,
        int Skip, int Take);

    public sealed record ArchiveRow(Guid StepId, Guid InstanceId, long RequestNumber, Guid TemplateId, Guid? VersionId,
        Guid TemplateStepId, string WorkflowName, string StepName, string Status, DateTime At, string? FieldValues);

    public interface IArchiveSearch
    {
        /// <summary>Null when searching works; otherwise why not (for the user).</summary>
        Task<string?> UnavailableReasonAsync();

        /// <summary>Submitted steps whose search text has every word (normalized like SearchText), newest first.</summary>
        Task<List<ArchiveRow>> FindAsync(ArchiveQuery query);
    }

    public interface ISearchService
    {
        Task<ServiceResult<SearchResultDto>> SearchAsync(SearchRequest request);
    }

    /// <summary>
    /// Search in requests (README plan "Finished processes"): a request number opens that request; words are
    /// found in the values of submitted steps (never in comments). What a person may see is the read rule
    /// (RequestAccess) in its stored part: requests they or the people under them in the management chain started or
    /// acted on; administrators see all.
    /// </summary>
    public class SearchService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        IAssigneeResolver assigneeResolver,
        ITemplateWorkflowRepository templateRepository,
        IWorkflowInstanceRepository instanceRepository,
        IRequestAccess access,
        IDesignVersions versions,
        IArchiveSearch archive,
        IProjectAccess projectAccess,
        ITicketSearch ticketSearch,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectTicket> ticketRepository) : ISearchService
    {
        public const int PageSize = 50;
        /// <summary>At most this many tickets are found by words (above the processes).</summary>
        public const int TicketHits = 20;
        private const int MaxWords = 8;

        public async Task<ServiceResult<SearchResultDto>> SearchAsync(SearchRequest request)
        {
            var user = currentUser.UserId is Guid userId ? await userRepository.GetByIdAsync(userId) : null;
            if (user is null)
                return ServiceResult<SearchResultDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);

            var page = Math.Max(0, request.Page);
            var result = new SearchResultDto
            {
                Page = page,
                Processes = (await templateRepository.GetAllAsync())
                    .Where(t => !t.Isdeleted)
                    .OrderBy(t => t.Name)
                    .Select(t => new SearchProcessDto { Id = t.Id, Name = t.Name })
                    .ToList()
            };

            var q = request.Q?.Trim() ?? string.Empty;
            if (q.Length == 0)
            {
                result.Available = await archive.UnavailableReasonAsync() is null;
                return ServiceResult<SearchResultDto>.Success(result);
            }

            // A request number (digits only) opens that request.
            if (q.All(char.IsAsciiDigit) && long.TryParse(q, out var number))
            {
                result.Available = true;
                if (await instanceRepository.FindIdByNumberAsync(number) is Guid instanceId && await access.CanReadAsync(instanceId)
                    && await instanceRepository.GetFlowAsync(instanceId) is { } instance)
                {
                    result.Hits.Add(new SearchHitDto
                    {
                        RequestNumber = instance.Requestnumber,
                        InstanceId = instance.Id,
                        WorkflowName = instance.TemplateWorkflow?.Name ?? string.Empty,
                        Status = instance.Status.ToString(),
                        At = AsUtc(instance.Startedat)
                    });
                }
                return ServiceResult<SearchResultDto>.Success(result);
            }

            // A ticket key of a project (ERP-12) opens that ticket; one whose project is unknown is searched as words.
            if (TicketKeys.TryParse(q, out var code, out var ticketNumber) && projectAccess.Find(code.ToUpperInvariant()) is { } keyProject)
            {
                result.Available = true;
                // The ticket where it is now (a moved ticket's old key finds it), for someone who may browse that project; for
                // anyone else, as for a number no ticket has: the key asked, so its current key is not told.
                var found = projectAccess.FindTicket(q);
                if (found is { } there && !projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, there.Project).CanBrowse)
                    found = null;
                var project = found?.Project ?? keyProject;
                var foundId = found?.Ticket.Id;
                result.TicketKey = found is { } hit ? TicketKeys.Of(hit.Project.Code, hit.Ticket.Number) : TicketKeys.Of(project.Code, ticketNumber);
                if (foundId is not null)
                {
                    result.Tickets.AddRange(ticketRepository.Where(t => t.Id == foundId)
                        .Select(t => new { t.Title, Status = t.TicketStatus!.Name, t.TicketStatus.Category })
                        .AsEnumerable()
                        .Select(t => new SearchTicketDto
                        {
                            Key = result.TicketKey,
                            Title = t.Title,
                            ProjectName = project.Name,
                            Status = t.Status,
                            Category = t.Category.ToString()
                        }));
                }
                return ServiceResult<SearchResultDto>.Success(result);
            }

            var words = Words(q);
            // The tickets the words find (the first page only), in the projects the caller may browse.
            if (page == 0 && words.Count > 0 && await ticketSearch.UnavailableReasonAsync() is null)
                result.Tickets.AddRange(await TicketHitsAsync(user, words));

            var reason = await archive.UnavailableReasonAsync();
            if (reason is not null)
            {
                result.Message = reason;
                return ServiceResult<SearchResultDto>.Success(result);
            }
            result.Available = true;
            if (words.Count == 0)
                return ServiceResult<SearchResultDto>.Success(result);

            // Who sees what: everything (administrator), else what they or their team took part in.
            var readers = (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin)
                ? null : (await assigneeResolver.LoadAsync(DateTime.UtcNow)).TeamOf(user.Id).ToList();
            var rows = await archive.FindAsync(new ArchiveQuery(words, request.Process, request.From?.Date, request.To?.Date.AddDays(1),
                readers, page * PageSize, PageSize + 1));
            result.HasMore = rows.Count > PageSize;

            foreach (var row in rows.Take(PageSize))
            {
                var hit = new SearchHitDto
                {
                    RequestNumber = row.RequestNumber,
                    InstanceId = row.InstanceId,
                    StepId = row.StepId,
                    WorkflowName = row.WorkflowName,
                    StepName = row.StepName,
                    Status = row.Status,
                    At = AsUtc(row.At)
                };
                // The field's label as the request's own version names it.
                if (row.FieldValues is not null && await versions.OfInstanceAsync(row.TemplateId, row.VersionId) is { } design)
                {
                    hit.StepName = design.Template.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == row.TemplateStepId)?.Name ?? hit.StepName;
                    (hit.FieldLabel, hit.FieldValue) = Matched(SearchText.FieldsOf(design.Template), FormValues.Parse(row.FieldValues), words);
                }
                result.Hits.Add(hit);
            }
            return ServiceResult<SearchResultDto>.Success(result);
        }

        // The tickets the words find: only in the projects the caller may browse (ProjectAccess, as on every work tracking screen).
        private async Task<List<SearchTicketDto>> TicketHitsAsync(User user, IReadOnlyList<string> words)
        {
            var grants = await permissionResolver.LoadAsync();
            var projects = projectRepository.Where(p => !p.Isdeleted).ToList()
                .Where(p => projectAccess.RightsOf(grants, user, p).CanBrowse)
                .ToDictionary(p => p.Id);
            if (projects.Count == 0)
                return [];
            var ids = await ticketSearch.FindAsync(words, projects.Keys.ToList(), TicketHits);
            var rows = ticketRepository.Where(t => ids.Contains(t.Id))
                .Select(t => new { t.Id, t.Projectid, t.Number, t.Title, Status = t.TicketStatus!.Name, t.TicketStatus.Category })
                .ToList()
                .ToDictionary(t => t.Id);
            return ids.Where(rows.ContainsKey).Select(id => rows[id]).Select(t => new SearchTicketDto
            {
                Key = TicketKeys.Of(projects[t.Projectid].Code, t.Number),
                Title = t.Title,
                ProjectName = projects[t.Projectid].Name,
                Status = t.Status,
                Category = t.Category.ToString()
            }).ToList();
        }

        /// <summary>The query's words, normalized like the stored text (SearchText.Normalize): letters and digits only.</summary>
        public static List<string> Words(string q) =>
            Regex.Split(SearchText.Normalize(q), @"[^\p{L}\p{N}]+")
                .Where(w => w.Length > 0)
                .Distinct()
                .Take(MaxWords)
                .ToList();

        // The first field whose text holds one of the words: shown under the hit so people see why it matched.
        private static (string? Label, string? Value) Matched(List<TemplateWorkflowField> fields, FormValues values, IReadOnlyList<string> words)
        {
            foreach (var field in fields.Where(f => f.Parentfieldid is null))
            {
                if (values.Get(field.Id) is not JsonElement)
                    continue;
                var own = fields.Where(f => f.Id == field.Id || f.Parentfieldid == field.Id).ToList();
                var plain = SearchText.Plain(values.Only([field.Id]), own);
                var normalized = SearchText.Normalize(plain);
                if (words.Any(w => normalized.Contains(w, StringComparison.Ordinal)))
                    return (field.Label, plain.Length > 160 ? plain[..160] + "…" : plain);
            }
            return (null, null);
        }

        private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}

