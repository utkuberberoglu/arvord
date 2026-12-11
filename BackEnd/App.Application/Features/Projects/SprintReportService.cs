using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Net;

namespace App.Application.Features.Projects
{
    public record SprintDayDto
    {
        /// <summary>yyyy-MM-dd (UTC).</summary>
        public string Day { get; set; } = string.Empty;
        public decimal Remaining { get; set; }
    }

    /// <summary>A sprint's burndown: the points open in it when it started, then at the end of each day.</summary>
    public record SprintBurndownDto
    {
        public Guid SprintId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string StartDay { get; set; } = string.Empty;
        /// <summary>The planned end day (yyyy-MM-dd), the day the guide line reaches 0.</summary>
        public string? EndDay { get; set; }
        public bool IsClosed { get; set; }
        public decimal Start { get; set; }
        public List<SprintDayDto> Days { get; set; } = new();
    }

    public record SprintVelocityDto
    {
        public Guid SprintId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Committed { get; set; }
        public decimal Completed { get; set; }
    }

    /// <summary>A project's sprint reports: the sprints to choose from (the running one, then the closed ones, newest first), one sprint's burndown, the last closed sprints' velocity.</summary>
    public record SprintReportDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public List<SprintOptionDto> Sprints { get; set; } = new();
        public SprintBurndownDto? Burndown { get; set; }
        public List<SprintVelocityDto> Velocity { get; set; } = new();
    }

    /// <summary>
    /// A project's sprint reports (2026-11-06): burndown (story points still open in a sprint, day by day) and velocity
    /// (committed and completed points of the last closed sprints), counted from the tickets' history by SprintHistory -
    /// nothing is stored for them. Everyone who may see the project; the project needs Sprints and Estimation.
    /// </summary>
    public interface ISprintReportService
    {
        Task<ServiceResult<SprintReportDto>> GetAsync(string? code, Guid? sprintId);
    }

    public sealed class SprintReportService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectTicketChange> changeRepository,
        IGenericRepository<TicketStatus> statusRepository) : ISprintReportService
    {
        private const int VelocitySprints = 7;
        private static readonly string[] Columns = [TicketColumns.Sprint, TicketColumns.StoryPoints, TicketColumns.Deleted];

        public async Task<ServiceResult<SprintReportDto>> GetAsync(string? code, Guid? sprintId)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            if (projectAccess.Find(code) is not { } project)
                return Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound);
            var rights = projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project);
            if (!rights.CanBrowse)
                return Fail(Text.Of("common.cannotSeeProject"), HttpStatusCode.Forbidden);
            var features = projectAccess.FeaturesOf(project.Id);
            foreach (var feature in new[] { ProjectFeatureKind.Sprints, ProjectFeatureKind.Estimation })
                if (!features.Contains(feature))
                    return Fail(ProjectFeatureRules.Off(feature), HttpStatusCode.Conflict);

            var projectId = project.Id;
            var started = sprintRepository.Where(s => s.Projectid == projectId && s.Startedat != null).ToList();
            var running = started.Where(s => s.Completedat is null).OrderByDescending(s => s.Startedat).ToList();
            var closed = started.Where(s => s.Completedat is not null).OrderByDescending(s => s.Completedat).ToList();
            var shown = running.Concat(closed).ToList();
            var chosen = sprintId is Guid id ? shown.FirstOrDefault(s => s.Id == id) : shown.FirstOrDefault();
            var velocity = closed.Take(VelocitySprints).ToList();
            var wanted = velocity.Select(s => (Guid?)s.Id).Append(chosen?.Id).Where(s => s is not null).Select(s => s!.Value).Distinct().ToList();

            var dto = new SprintReportDto
            {
                Project = projectAccess.HeaderOf(project, rights),
                Sprints = shown.Select(s => new SprintOptionDto { Id = s.Id, Name = s.Name, State = SprintRules.StateOf(s).ToString() }).ToList()
            };
            if (wanted.Count == 0)
                return ServiceResult<SprintReportDto>.Success(dto);

            var timelines = TimelinesOf(wanted);
            var done = statusRepository.Where(s => s.Category == TicketStatusCategory.Done).Select(s => s.Id).ToHashSet();
            bool IsDone(Guid status) => done.Contains(status);
            string Day(DateTime d) => d.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture);

            if (chosen is not null)
            {
                var end = chosen.Completedat ?? DateTime.UtcNow;
                dto.Burndown = new SprintBurndownDto
                {
                    SprintId = chosen.Id,
                    Name = chosen.Name,
                    StartDay = Day(chosen.Startedat!.Value),
                    EndDay = chosen.Enddate is DateTime planned ? Day(planned) : null,
                    IsClosed = chosen.Completedat is not null,
                    Start = SprintHistory.PointsAt(timelines, chosen.Id, chosen.Startedat.Value, IsDone, open: true),
                    Days = SprintHistory.Burndown(timelines, chosen.Id, chosen.Startedat.Value, end, IsDone, completed: chosen.Completedat is not null)
                        .Select(d => new SprintDayDto { Day = Day(d.Day), Remaining = d.Remaining }).ToList()
                };
            }
            dto.Velocity = velocity.AsEnumerable().Reverse().Select(s =>
            {
                var (committed, completed) = SprintHistory.Velocity(timelines, s.Id, s.Startedat!.Value, s.Completedat!.Value, IsDone);
                return new SprintVelocityDto { SprintId = s.Id, Name = s.Name, Committed = committed, Completed = completed };
            }).ToList();
            return ServiceResult<SprintReportDto>.Success(dto);
        }

        // The tickets that are or ever were in one of the sprints (wherever they are now), each walked back through its history.
        private List<IReadOnlyList<TicketState>> TimelinesOf(List<Guid> sprintIds)
        {
            var names = sprintIds.Select(s => s.ToString()).ToList();
            var once = changeRepository.Where(c => c.Items.Any(i => i.Field == TicketColumns.Sprint && i.Oldvalue != null && names.Contains(i.Oldvalue)))
                .Select(c => c.Projectticketid);
            var tickets = ticketRepository.Where(t => (t.Projectsprintid != null && sprintIds.Contains(t.Projectsprintid.Value)) || once.Contains(t.Id))
                .Select(t => new { t.Id, t.Createdat, t.Projectsprintid, t.Storypoints, t.Ticketstatusid, t.Isdeleted }).ToList();
            var ids = tickets.Select(t => t.Id).ToList();
            var changes = changeRepository.Where(c => ids.Contains(c.Projectticketid))
                .Select(c => new
                {
                    c.Projectticketid,
                    c.Number,
                    c.Createdat,
                    c.Oldstatusid,
                    Items = c.Items.Where(i => Columns.Contains(i.Field)).Select(i => new { i.Field, i.Oldvalue }).ToList()
                }).ToList().ToLookup(c => c.Projectticketid);
            return tickets.Select(t => (IReadOnlyList<TicketState>)SprintHistory.StatesOf(new TicketTimeline(t.Id, t.Createdat, t.Projectsprintid, t.Storypoints, t.Ticketstatusid, t.Isdeleted,
                changes[t.Id].Select(c => new TicketChangeRecord(c.Number, c.Createdat, c.Oldstatusid,
                    c.Items.ToDictionary(i => i.Field, i => i.Oldvalue))).ToList()))).ToList();
        }

        private static ServiceResult<SprintReportDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<SprintReportDto>.Fail(message, status);
    }
}
