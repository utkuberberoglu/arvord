using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Caching;
using App.Application.Features.Reports;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Net;
using System.Text.Json;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A period of days asked for (yyyy-MM-dd, UTC; none: the last 30 days), and what the time report groups by and whose.</summary>
    public record WorkReportQuery(string? From = null, string? To = null, string? Group = null, Guid? Person = null);

    /// <summary>A ticket in a report's list.</summary>
    public record ReportTicketDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Owner { get; set; }
        public decimal? Points { get; set; }
    }

    public record ReportVersionOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsReleased { get; set; }
    }

    /// <summary>A day of a version's burndown: its tickets still open at the day's end, and their points.</summary>
    public record ReportOpenDayDto
    {
        public string Day { get; set; } = string.Empty;
        public int Open { get; set; }
        public decimal OpenPoints { get; set; }
    }

    /// <summary>What a version shipped, by ticket type (its release notes).</summary>
    public record ReportShippedDto
    {
        public string Type { get; set; } = string.Empty;
        public List<ReportTicketDto> Tickets { get; set; } = new();
    }

    /// <summary>
    /// A version's page: the versions to choose from, the one chosen - its days, its tickets (fix version) by category and
    /// one by one, what it shipped (the done ones by type), and its burndown (its tickets still open each day, from its
    /// start - or its first ticket's - to its release or today).
    /// </summary>
    public record VersionReportDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public List<ReportVersionOptionDto> Versions { get; set; } = new();
        public Guid? VersionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? StartDay { get; set; }
        public string? ReleaseDay { get; set; }
        public bool IsReleased { get; set; }
        public int ToDo { get; set; }
        public int InProgress { get; set; }
        public int Done { get; set; }
        public List<ReportTicketDto> Tickets { get; set; } = new();
        public List<ReportShippedDto> Shipped { get; set; } = new();
        public List<ReportOpenDayDto> Burndown { get; set; } = new();
        /// <summary>Its tickets' commits, branches and pull / merge requests (the code host's; null: none).</summary>
        public App.Application.Features.CodeHosts.VersionDevelopmentDto? Development { get; set; }
    }

    /// <summary>A component's tickets and time (ComponentId null: the tickets without a component).</summary>
    public record ComponentReportRowDto
    {
        public Guid? ComponentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Lead { get; set; }
        public int Total { get; set; }
        public int Open { get; set; }
        public int Done { get; set; }
        public decimal OpenPoints { get; set; }
        public int EstimateMinutes { get; set; }
        public int SpentMinutes { get; set; }
    }

    public record ComponentReportDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public List<ComponentReportRowDto> Rows { get; set; } = new();
    }

    /// <summary>A group of the time report: its name and the time logged in it; a ticket's also its estimate and all its time.</summary>
    public record TimeReportRowDto
    {
        public string Name { get; set; } = string.Empty;
        public int Minutes { get; set; }
        public int? EstimateMinutes { get; set; }
        public int? SpentMinutes { get; set; }
    }

    /// <summary>The time logged in the period, by person, ticket, component, version, day or week; one person's or everyone's.</summary>
    public record TimeReportDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        public Guid? PersonId { get; set; }
        public List<PersonOptionDto> People { get; set; } = new();
        public List<TimeReportRowDto> Rows { get; set; } = new();
        public int TotalMinutes { get; set; }
        /// <summary>The download formats (the registered exporters).</summary>
        public List<string> Formats { get; set; } = new();
    }

    /// <summary>
    /// A person's work in the period: the tickets of theirs done in it and their points, the time they logged, how close the
    /// estimates of their done tickets were (estimate ÷ time spent, %; 100 = exact, under 100 = took longer) and how many
    /// days such a ticket took on average.
    /// </summary>
    public record PerformanceRowDto
    {
        public Guid PersonId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Done { get; set; }
        public decimal Points { get; set; }
        public int LoggedMinutes { get; set; }
        public int? Accuracy { get; set; }
        public decimal? CycleDays { get; set; }
    }

    public record PerformanceReportDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public List<PerformanceRowDto> Rows { get; set; } = new();
    }

    public record FlowStatusDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>A day: tickets opened and resolved in it, and at its end how many were in each status (FlowReportDto.Statuses' order).</summary>
    public record FlowDayDto
    {
        public string Day { get; set; } = string.Empty;
        public int Created { get; set; }
        public int Resolved { get; set; }
        public List<int> InStatus { get; set; } = new();
    }

    /// <summary>A ticket done in the period: the day it was done and how many days its work took.</summary>
    public record CycleTicketDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string DoneDay { get; set; } = string.Empty;
        public decimal Days { get; set; }
    }

    /// <summary>Created against resolved, the cumulative flow (tickets per status each day) and the cycle time of the tickets done.</summary>
    public record FlowReportDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public List<FlowStatusDto> Statuses { get; set; } = new();
        public List<FlowDayDto> Days { get; set; } = new();
        public List<CycleTicketDto> Cycle { get; set; } = new();
        public decimal? AverageDays { get; set; }
        public decimal? MedianDays { get; set; }
    }

    /// <summary>
    /// A project's work reports (owner, 2026-12-10, README "To do" 6 C-F): a version's page and burndown, the components,
    /// the time logged (and its download), each person's work, created against resolved, the cumulative flow and the cycle
    /// time. Counted from the tickets, their history (WorkReportRules, SprintHistory) and their work logs - nothing is stored
    /// for them. Everyone who may see the project; the sprint reports stay ISprintReportService's.
    /// </summary>
    public interface IProjectReportsService
    {
        Task<ServiceResult<VersionReportDto>> VersionAsync(string? code, Guid? versionId);
        Task<ServiceResult<ComponentReportDto>> ComponentsAsync(string? code);
        Task<ServiceResult<TimeReportDto>> TimeAsync(string? code, WorkReportQuery query);
        Task<ServiceResult<ReportFile>> TimeFileAsync(string? code, WorkReportQuery query, string? format);
        Task<ServiceResult<PerformanceReportDto>> PerformanceAsync(string? code, WorkReportQuery query);
        Task<ServiceResult<FlowReportDto>> FlowAsync(string? code, WorkReportQuery query);
    }

    public sealed class ProjectReportsService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IOrganizationRows organization,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectTicketChange> changeRepository,
        IGenericRepository<ProjectTicketWorklog> worklogRepository,
        IGenericRepository<ProjectVersion> versionRepository,
        IGenericRepository<ProjectTicketVersion> ticketVersionRepository,
        IGenericRepository<ProjectComponent> componentRepository,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketType> typeRepository,
        IEnumerable<IReportExporter> exporters,
        App.Application.Features.CodeHosts.ICodeDevelopment development) : IProjectReportsService
    {
        /// <summary>The time report's groups.</summary>
        public static readonly string[] Groups = ["person", "ticket", "component", "version", "day", "week"];
        private const int MostDays = 366;
        private const int DefaultDays = 30;
        private static readonly string[] Columns = [TicketColumns.Sprint, TicketColumns.StoryPoints, TicketColumns.Deleted];

        private sealed record Scene(Project Project, ProjectHeaderDto Header);
        private sealed record Ticket(ProjectTicket Row, IReadOnlyList<TicketState> States);
        private sealed record Kinds(Dictionary<Guid, TicketStatus> Statuses)
        {
            public bool IsDone(Guid status) => Statuses.TryGetValue(status, out var s) && s.Category == TicketStatusCategory.Done;
            public bool IsToDo(Guid status) => !Statuses.TryGetValue(status, out var s) || s.Category == TicketStatusCategory.ToDo;
        }

        public async Task<ServiceResult<VersionReportDto>> VersionAsync(string? code, Guid? versionId)
        {
            var (scene, refused) = await OpenAsync<VersionReportDto>(code);
            if (scene is null)
                return refused!;
            var projectId = scene.Project.Id;
            var versions = versionRepository.Where(v => v.Projectid == projectId && !v.Isdeleted).OrderBy(v => v.Sortorder).ThenBy(v => v.Name).ToList();
            var dto = new VersionReportDto
            {
                Project = scene.Header,
                Versions = versions.Select(v => new ReportVersionOptionDto { Id = v.Id, Name = v.Name, IsReleased = v.Isreleased }).ToList()
            };
            // The one asked for; else the first not released yet; else the last released.
            var version = versions.FirstOrDefault(v => v.Id == versionId)
                ?? versions.FirstOrDefault(v => !v.Isreleased && !v.Isarchived)
                ?? versions.LastOrDefault();
            if (version is null)
                return ServiceResult<VersionReportDto>.Success(dto);

            var chosenId = version.Id;
            var ticketIds = ticketVersionRepository.Where(t => t.Projectversionid == chosenId && t.Kind == "Fix").Select(t => t.Projectticketid).ToList();
            var tickets = TicketsOf(t => t.Projectid == projectId && !t.Isdeleted && ticketIds.Contains(t.Id));
            var kinds = KindsOf();
            var lines = await LinesAsync(scene.Project, tickets.Select(t => t.Row), kinds);
            dto.VersionId = version.Id;
            dto.Name = version.Name;
            dto.Description = version.Description;
            dto.StartDay = DayOrNull(version.Startdate);
            dto.ReleaseDay = DayOrNull(version.Releasedate);
            dto.IsReleased = version.Isreleased;
            dto.ToDo = lines.Count(l => l.Category == nameof(TicketStatusCategory.ToDo));
            dto.InProgress = lines.Count(l => l.Category == nameof(TicketStatusCategory.InProgress));
            dto.Done = lines.Count(l => l.Category == nameof(TicketStatusCategory.Done));
            dto.Tickets = lines.OrderBy(l => CategoryRank(l.Category)).ThenBy(l => l.Key, KeyOrder.Instance).ToList();
            dto.Shipped = lines.Where(l => l.Category == nameof(TicketStatusCategory.Done)).GroupBy(l => l.Type).OrderBy(g => g.Key)
                .Select(g => new ReportShippedDto { Type = g.Key, Tickets = g.OrderBy(l => l.Key, KeyOrder.Instance).ToList() }).ToList();
            dto.Development = development.OfTickets(tickets.Select(t => t.Row.Id).ToList());

            if (tickets.Count > 0)
            {
                var first = version.Startdate ?? tickets.Min(t => t.Row.Createdat);
                var last = version.Isreleased && version.Releasedate is DateTime released && released < DateTime.UtcNow ? released : DateTime.UtcNow;
                if (last < first)
                    last = first;
                if ((last.Date - first.Date).TotalDays >= MostDays)
                    first = last.Date.AddDays(1 - MostDays);
                dto.Burndown = WorkReportRules.Days(first, last).Select(day =>
                {
                    var open = tickets.Select(t => WorkReportRules.AtEndOf(t.States, day)).Where(s => s is not null && !kinds.IsDone(s.Status)).ToList();
                    return new ReportOpenDayDto { Day = Day(day), Open = open.Count, OpenPoints = open.Sum(s => s!.Points ?? 0) };
                }).ToList();
            }
            return ServiceResult<VersionReportDto>.Success(dto);
        }

        public async Task<ServiceResult<ComponentReportDto>> ComponentsAsync(string? code)
        {
            var (scene, refused) = await OpenAsync<ComponentReportDto>(code);
            if (scene is null)
                return refused!;
            var projectId = scene.Project.Id;
            var kinds = KindsOf();
            var tickets = ticketRepository.Where(t => t.Projectid == projectId && !t.Isdeleted)
                .Select(t => new { t.Id, t.Ticketstatusid, t.Storypoints, t.Estimateminutes }).ToList();
            var ids = tickets.Select(t => t.Id).ToList();
            var links = ticketComponentRepository.Where(c => ids.Contains(c.Projectticketid)).Select(c => new { c.Projectticketid, c.Projectcomponentid }).ToList();
            var spent = worklogRepository.Where(w => ids.Contains(w.Projectticketid)).GroupBy(w => w.Projectticketid)
                .Select(g => new { Ticket = g.Key, Minutes = g.Sum(w => w.Minutes) }).ToList().ToDictionary(x => x.Ticket, x => x.Minutes);
            var people = (await organization.GetAsync()).Users.ToDictionary(u => u.Id);
            var components = componentRepository.Where(c => c.Projectid == projectId && !c.Isdeleted).OrderBy(c => c.Name).ToList();

            ComponentReportRowDto Row(Guid? id, string name, Guid? lead, IEnumerable<Guid> of)
            {
                var mine = tickets.Where(t => of.Contains(t.Id)).ToList();
                var open = mine.Where(t => !kinds.IsDone(t.Ticketstatusid)).ToList();
                return new ComponentReportRowDto
                {
                    ComponentId = id,
                    Name = name,
                    Lead = lead is Guid l && people.TryGetValue(l, out var person) ? PersonName.Of(person) : null,
                    Total = mine.Count,
                    Open = open.Count,
                    Done = mine.Count - open.Count,
                    OpenPoints = open.Sum(t => t.Storypoints ?? 0),
                    EstimateMinutes = mine.Sum(t => t.Estimateminutes ?? 0),
                    SpentMinutes = mine.Sum(t => spent.GetValueOrDefault(t.Id))
                };
            }
            var rows = components.Select(c => Row(c.Id, c.Name, c.Leaduserid,
                links.Where(l => l.Projectcomponentid == c.Id).Select(l => l.Projectticketid).ToHashSet())).ToList();
            var linked = links.Select(l => l.Projectticketid).ToHashSet();
            var none = Row(null, Text.Of("workReports.noComponent"), null, ids.Where(i => !linked.Contains(i)).ToHashSet());
            if (none.Total > 0)
                rows.Add(none);
            return ServiceResult<ComponentReportDto>.Success(new ComponentReportDto { Project = scene.Header, Rows = rows });
        }

        public async Task<ServiceResult<TimeReportDto>> TimeAsync(string? code, WorkReportQuery query)
        {
            var (scene, refused) = await OpenAsync<TimeReportDto>(code);
            if (scene is null)
                return refused!;
            var (first, last, problem) = PeriodOf(query);
            if (problem is not null)
                return ServiceResult<TimeReportDto>.Fail(problem);
            var group = Groups.Contains(query.Group) ? query.Group! : Groups[0];
            var projectId = scene.Project.Id;
            var (since, until) = (first, last.AddDays(1));
            var logs = (from w in worklogRepository.Where(w => w.Startedat >= since && w.Startedat < until)
                        join t in ticketRepository.Where(t => t.Projectid == projectId) on w.Projectticketid equals t.Id
                        select new { w.Projectticketid, w.Userid, w.Startedat, w.Minutes }).ToList();
            var people = (await organization.GetAsync()).Users.ToDictionary(u => u.Id);
            string NameOf(Guid id) => people.TryGetValue(id, out var person) ? PersonName.Of(person) : string.Empty;
            var dto = new TimeReportDto
            {
                Project = scene.Header,
                From = Day(first),
                To = Day(last),
                Group = group,
                PersonId = query.Person,
                People = logs.Select(l => l.Userid).Distinct().Select(id => new PersonOptionDto { Id = id, Name = NameOf(id) }).OrderBy(p => p.Name).ToList(),
                Formats = exporters.Select(e => e.Format).ToList()
            };
            if (query.Person is Guid only)
                logs = logs.Where(l => l.Userid == only).ToList();

            var ticketIds = logs.Select(l => l.Projectticketid).Distinct().ToList();
            var tickets = ticketRepository.Where(t => ticketIds.Contains(t.Id)).Select(t => new { t.Id, t.Number, t.Title, t.Estimateminutes }).ToList().ToDictionary(t => t.Id);
            Dictionary<Guid, List<string>> NamesOf(IEnumerable<(Guid Ticket, string Name)> pairs) =>
                pairs.GroupBy(p => p.Ticket).ToDictionary(g => g.Key, g => g.Select(p => p.Name).OrderBy(n => n).ToList());
            // The pairs are read first and made tuples here: PostgreSQL would read a tuple in the query as one ROW value.
            var componentNames = group == "component"
                ? NamesOf((from c in ticketComponentRepository.Where(c => ticketIds.Contains(c.Projectticketid))
                           join p in componentRepository.Where(p => !p.Isdeleted) on c.Projectcomponentid equals p.Id
                           select new { c.Projectticketid, p.Name }).AsEnumerable().Select(x => (x.Projectticketid, x.Name)))
                : [];
            var versionNames = group == "version"
                ? NamesOf((from v in ticketVersionRepository.Where(v => ticketIds.Contains(v.Projectticketid) && v.Kind == "Fix")
                           join p in versionRepository.Where(p => !p.Isdeleted) on v.Projectversionid equals p.Id
                           select new { v.Projectticketid, p.Name }).AsEnumerable().Select(x => (x.Projectticketid, x.Name)))
                : [];
            var spentAll = group == "ticket"
                ? worklogRepository.Where(w => ticketIds.Contains(w.Projectticketid)).GroupBy(w => w.Projectticketid)
                    .Select(g => new { Ticket = g.Key, Minutes = g.Sum(w => w.Minutes) }).ToList().ToDictionary(x => x.Ticket, x => x.Minutes)
                : [];
            string KeyOf(Guid ticket) => tickets.TryGetValue(ticket, out var t) ? TicketKeys.Of(scene.Project.Code, t.Number) : string.Empty;

            // A log goes to one group (a ticket with two components or versions: the first by name).
            string GroupOf(Guid ticket, Guid person, DateTime at) => group switch
            {
                "ticket" => $"{KeyOf(ticket)} {tickets.GetValueOrDefault(ticket)?.Title}".Trim(),
                "component" => componentNames.TryGetValue(ticket, out var c) ? c[0] : Text.Of("workReports.noComponent"),
                "version" => versionNames.TryGetValue(ticket, out var v) ? v[0] : Text.Of("workReports.noVersion"),
                "day" => Day(at),
                "week" => WorkReportRules.WeekOf(at),
                _ => NameOf(person)
            };
            var rows = logs.GroupBy(l => (Name: GroupOf(l.Projectticketid, l.Userid, l.Startedat), Ticket: group == "ticket" ? l.Projectticketid : Guid.Empty))
                .Select(g => new TimeReportRowDto
                {
                    Name = g.Key.Name,
                    Minutes = g.Sum(l => l.Minutes),
                    EstimateMinutes = group == "ticket" ? tickets.GetValueOrDefault(g.Key.Ticket)?.Estimateminutes : null,
                    SpentMinutes = group == "ticket" ? spentAll.GetValueOrDefault(g.Key.Ticket) : null
                });
            dto.Rows = (group is "day" or "week" ? rows.OrderBy(r => r.Name) : rows.OrderByDescending(r => r.Minutes).ThenBy(r => r.Name)).ToList();
            dto.TotalMinutes = dto.Rows.Sum(r => r.Minutes);
            return ServiceResult<TimeReportDto>.Success(dto);
        }

        public async Task<ServiceResult<ReportFile>> TimeFileAsync(string? code, WorkReportQuery query, string? format)
        {
            var exporter = exporters.FirstOrDefault(e => e.Format.Equals(format, StringComparison.OrdinalIgnoreCase));
            if (exporter is null)
                return ServiceResult<ReportFile>.Fail(Text.Of("common.chooseFileFormat"));
            var report = await TimeAsync(code, query);
            if (report.IsFail)
                return ServiceResult<ReportFile>.Fail(report.ErrorMessage!, report.Status);
            var data = report.Data!;
            var rows = data.Rows.Select(r => new { r.Name, Hours = Math.Round(r.Minutes / 60m, 2), Estimate = r.EstimateMinutes is int e ? Math.Round(e / 60m, 2) : (decimal?)null, Spent = r.SpentMinutes is int s ? Math.Round(s / 60m, 2) : (decimal?)null }).ToList();
            var columns = data.Group == "ticket" ? new List<string> { "name", "hours", "estimate", "spent" } : ["name", "hours"];
            var labels = data.Group == "ticket"
                ? new List<string> { Text.Of($"workReports.group.{data.Group}"), Text.Of("workReports.hours"), Text.Of("workReports.estimateHours"), Text.Of("workReports.spentHours") }
                : [Text.Of($"workReports.group.{data.Group}"), Text.Of("workReports.hours")];
            var title = Text.Of("workReports.timeFile", new { project = data.Project.Code, from = data.From, to = data.To });
            return ServiceResult<ReportFile>.Success(ReportFile.Of(ReportTable.From(title, columns, labels, JsonSerializer.SerializeToElement(rows, Web)), exporter));
        }

        public async Task<ServiceResult<PerformanceReportDto>> PerformanceAsync(string? code, WorkReportQuery query)
        {
            var (scene, refused) = await OpenAsync<PerformanceReportDto>(code);
            if (scene is null)
                return refused!;
            var (first, last, problem) = PeriodOf(query);
            if (problem is not null)
                return ServiceResult<PerformanceReportDto>.Fail(problem);
            var projectId = scene.Project.Id;
            var (since, until) = (first, last.AddDays(1));
            var kinds = KindsOf();
            var done = TicketsOf(t => t.Projectid == projectId && !t.Isdeleted && t.Owneruserid != null)
                .Select(t => (Ticket: t, DoneAt: WorkReportRules.DoneAt(t.States, kinds.IsDone)))
                .Where(x => x.DoneAt >= since && x.DoneAt < until).ToList();
            var doneIds = done.Select(d => d.Ticket.Row.Id).ToList();
            var spentOnDone = worklogRepository.Where(w => doneIds.Contains(w.Projectticketid)).GroupBy(w => w.Projectticketid)
                .Select(g => new { Ticket = g.Key, Minutes = g.Sum(w => w.Minutes) }).ToList().ToDictionary(x => x.Ticket, x => x.Minutes);
            var logged = (from w in worklogRepository.Where(w => w.Startedat >= since && w.Startedat < until)
                          join t in ticketRepository.Where(t => t.Projectid == projectId) on w.Projectticketid equals t.Id
                          group w by w.Userid into g
                          select new { Person = g.Key, Minutes = g.Sum(w => w.Minutes) }).ToList().ToDictionary(x => x.Person, x => x.Minutes);
            var people = (await organization.GetAsync()).Users.ToDictionary(u => u.Id);

            var rows = done.Select(d => d.Ticket.Row.Owneruserid!.Value).Concat(logged.Keys).Distinct().Select(person =>
            {
                var mine = done.Where(d => d.Ticket.Row.Owneruserid == person).ToList();
                var timed = mine.Where(d => (d.Ticket.Row.Estimateminutes ?? 0) > 0 && spentOnDone.GetValueOrDefault(d.Ticket.Row.Id) > 0).ToList();
                var estimate = timed.Sum(d => d.Ticket.Row.Estimateminutes ?? 0);
                var spent = timed.Sum(d => spentOnDone.GetValueOrDefault(d.Ticket.Row.Id));
                var cycles = mine.Select(d => WorkReportRules.CycleDays(d.Ticket.States, kinds.IsDone, kinds.IsToDo)).OfType<decimal>().ToList();
                return new PerformanceRowDto
                {
                    PersonId = person,
                    Name = people.TryGetValue(person, out var user) ? PersonName.Of(user) : string.Empty,
                    Done = mine.Count,
                    Points = mine.Sum(d => d.Ticket.Row.Storypoints ?? 0),
                    LoggedMinutes = logged.GetValueOrDefault(person),
                    Accuracy = spent > 0 ? (int)Math.Round(estimate * 100m / spent) : null,
                    CycleDays = cycles.Count > 0 ? Math.Round(cycles.Average(), 1) : null
                };
            }).OrderBy(r => r.Name).ToList();
            return ServiceResult<PerformanceReportDto>.Success(new PerformanceReportDto { Project = scene.Header, From = Day(first), To = Day(last), Rows = rows });
        }

        public async Task<ServiceResult<FlowReportDto>> FlowAsync(string? code, WorkReportQuery query)
        {
            var (scene, refused) = await OpenAsync<FlowReportDto>(code);
            if (scene is null)
                return refused!;
            var (first, last, problem) = PeriodOf(query);
            if (problem is not null)
                return ServiceResult<FlowReportDto>.Fail(problem);
            var projectId = scene.Project.Id;
            var kinds = KindsOf();
            var tickets = TicketsOf(t => t.Projectid == projectId);
            var days = WorkReportRules.Days(first, last).ToList();
            var ends = days.ToDictionary(d => d, d => tickets.Select(t => WorkReportRules.AtEndOf(t.States, d)).Where(s => s is not null).Select(s => s!.Status).ToList());
            // The statuses any ticket was in at a day's end, to do → done, then by name.
            var shown = ends.Values.SelectMany(s => s).Distinct().Select(id => kinds.Statuses.GetValueOrDefault(id)).OfType<TicketStatus>()
                .OrderBy(s => (int)s.Category).ThenBy(s => s.Name).ToList();
            var resolutions = tickets.SelectMany(t => WorkReportRules.Resolutions(t.States, kinds.IsDone)).GroupBy(at => at.Date).ToDictionary(g => g.Key, g => g.Count());
            var created = tickets.Where(t => !t.States[0].Removed).GroupBy(t => t.Row.Createdat.Date).ToDictionary(g => g.Key, g => g.Count());
            var (since, until) = (first, last.AddDays(1));
            var cycle = tickets.Select(t => (Ticket: t, DoneAt: WorkReportRules.DoneAt(t.States, kinds.IsDone), Days: WorkReportRules.CycleDays(t.States, kinds.IsDone, kinds.IsToDo)))
                .Where(x => x.DoneAt >= since && x.DoneAt < until && x.Days is not null)
                .OrderBy(x => x.DoneAt)
                .Select(x => new CycleTicketDto { Key = TicketKeys.Of(scene.Project.Code, x.Ticket.Row.Number), Title = x.Ticket.Row.Title, DoneDay = Day(x.DoneAt!.Value), Days = x.Days!.Value })
                .ToList();
            return ServiceResult<FlowReportDto>.Success(new FlowReportDto
            {
                Project = scene.Header,
                From = Day(first),
                To = Day(last),
                Statuses = shown.Select(s => new FlowStatusDto { Id = s.Id, Name = s.Name, Category = s.Category.ToString() }).ToList(),
                Days = days.Select(d => new FlowDayDto
                {
                    Day = Day(d),
                    Created = created.GetValueOrDefault(d),
                    Resolved = resolutions.GetValueOrDefault(d),
                    InStatus = shown.Select(s => ends[d].Count(x => x == s.Id)).ToList()
                }).ToList(),
                Cycle = cycle,
                AverageDays = cycle.Count > 0 ? Math.Round(cycle.Average(c => c.Days), 1) : null,
                MedianDays = WorkReportRules.Median(cycle.Select(c => c.Days).ToList())
            });
        }

        // ---- Shared ----------------------------------------------------------------------------------

        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        private async Task<(Scene? Scene, ServiceResult<T>? Refused)> OpenAsync<T>(string? code)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, ServiceResult<T>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            if (projectAccess.Find(code) is not { } project)
                return (null, ServiceResult<T>.Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            if (!rights.CanBrowse)
                return (null, ServiceResult<T>.Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden));
            return (new Scene(project, projectAccess.HeaderOf(project, rights)), null);
        }

        // The days asked for (UTC), both in; none: the last 30 days to today. At most a year; the first not after the last.
        private static (DateTime First, DateTime Last, string? Problem) PeriodOf(WorkReportQuery query)
        {
            static DateTime? Parse(string? day) =>
                DateTime.TryParseExact(day, TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d.Date : null;
            var last = Parse(query.To) ?? DateTime.UtcNow.Date;
            var first = Parse(query.From) ?? last.AddDays(1 - DefaultDays);
            return first > last || (last - first).TotalDays >= MostDays
                ? (first, last, Text.Of("workReports.chooseDays", new { most = MostDays }))
                : (first, last, null);
        }

        private Kinds KindsOf() => new(statusRepository.Where(_ => true).ToList().ToDictionary(s => s.Id));

        // The tickets wanted, each walked back through its history into its states (SprintHistory).
        private List<Ticket> TicketsOf(System.Linq.Expressions.Expression<Func<ProjectTicket, bool>> which)
        {
            var rows = ticketRepository.Where(which).ToList();
            var ids = rows.Select(t => t.Id).ToList();
            var changes = changeRepository.Where(c => ids.Contains(c.Projectticketid))
                .Select(c => new
                {
                    c.Projectticketid,
                    c.Number,
                    c.Createdat,
                    c.Oldstatusid,
                    Items = c.Items.Where(i => Columns.Contains(i.Field)).Select(i => new { i.Field, i.Oldvalue }).ToList()
                }).ToList().ToLookup(c => c.Projectticketid);
            return rows.Select(t => new Ticket(t, SprintHistory.StatesOf(new TicketTimeline(t.Id, t.Createdat, t.Projectsprintid, t.Storypoints, t.Ticketstatusid, t.Isdeleted,
                changes[t.Id].Select(c => new TicketChangeRecord(c.Number, c.Createdat, c.Oldstatusid, c.Items.ToDictionary(i => i.Field, i => i.Oldvalue))).ToList())))).ToList();
        }

        private async Task<List<ReportTicketDto>> LinesAsync(Project project, IEnumerable<ProjectTicket> tickets, Kinds kinds)
        {
            var types = typeRepository.Where(_ => true).ToList().ToDictionary(t => t.Id, t => t.Name);
            var people = (await organization.GetAsync()).Users.ToDictionary(u => u.Id);
            return tickets.Select(t => new ReportTicketDto
            {
                Key = TicketKeys.Of(project.Code, t.Number),
                Title = t.Title,
                Type = types.GetValueOrDefault(t.Tickettypeid) ?? string.Empty,
                Status = kinds.Statuses.GetValueOrDefault(t.Ticketstatusid)?.Name ?? string.Empty,
                Category = kinds.Statuses.GetValueOrDefault(t.Ticketstatusid)?.Category.ToString() ?? nameof(TicketStatusCategory.ToDo),
                Owner = t.Owneruserid is Guid o && people.TryGetValue(o, out var person) ? PersonName.Of(person) : null,
                Points = t.Storypoints
            }).ToList();
        }

        private static int CategoryRank(string category) =>
            category == nameof(TicketStatusCategory.InProgress) ? 0 : category == nameof(TicketStatusCategory.ToDo) ? 1 : 2;

        private static string Day(DateTime day) => day.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture);

        private static string? DayOrNull(DateTime? day) => day is DateTime d ? Day(d) : null;

        // Ticket keys in their numbers' order (ERP-9 before ERP-10).
        private sealed class KeyOrder : IComparer<string>
        {
            public static readonly KeyOrder Instance = new();

            public int Compare(string? x, string? y)
            {
                TicketKeys.TryParse(x, out _, out var a);
                TicketKeys.TryParse(y, out _, out var b);
                return a != b ? a.CompareTo(b) : string.CompareOrdinal(x, y);
            }
        }
    }
}
