using App.Application;
using App.Application.Features.Projects;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The work tracker's projects: the list and creating one, a project's board (its columns and cards, moving a
    /// card), its backlog (planning tickets into sprints, making a sprint), its tickets list, its settings and opening
    /// a ticket in it. A project is named by its code (ERP; a former code finds it too). Who may see and do what is
    /// decided by the services (ProjectAccess).
    /// </summary>
    public class ProjectsController(IProjectsService projects, IBoardService board, IBacklogService backlog, ITicketService tickets,
        ITicketListService ticketList, IProjectSettingsService settings, IProjectPermissionsService permissions, IProjectReleasesService releases, IProjectFiltersService filters, ITicketBulkService bulk, ISprintReportService reports,
        IProjectReportsService workReports) : CustomBaseController
    {
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<ProjectsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get([FromQuery] bool archived = false) => CreateActionResult(await projects.GetAsync(archived));

        [HttpGet("Trash")]
        [ProducesResponseType(typeof(ServiceResult<List<TrashedProjectDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Trash() => CreateActionResult(await projects.GetTrashAsync());

        [HttpPost("Trash/{id:guid}/Restore")]
        [ProducesResponseType(typeof(ServiceResult<List<TrashedProjectDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Restore(Guid id) => CreateActionResult(await projects.RestoreAsync(id));

        [HttpGet("NewForm")]
        [ProducesResponseType(typeof(ServiceResult<NewProjectFormDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> NewForm() => CreateActionResult(await projects.GetNewFormAsync());

        [HttpPost]
        [ProducesResponseType(typeof(ServiceResult<ProjectCreatedDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Create(CreateProjectRequest request) => CreateActionResult(await projects.CreateAsync(request));

        [HttpGet("{code}/Board")]
        [ProducesResponseType(typeof(ServiceResult<BoardDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Board(string code) => CreateActionResult(await board.GetAsync(code));

        [HttpPost("{code}/Board/Moves")]
        [ProducesResponseType(typeof(ServiceResult<BoardDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Move(string code, MoveCardRequest request) => CreateActionResult(await board.MoveAsync(code, request));

        [HttpGet("{code}/Backlog")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Backlog(string code) => CreateActionResult(await backlog.GetAsync(code));

        [HttpPost("{code}/Backlog/Moves")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Plan(string code, MoveBacklogTicketRequest request) => CreateActionResult(await backlog.MoveAsync(code, request));

        [HttpPost("{code}/Sprints")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateSprint(string code) => CreateActionResult(await backlog.CreateSprintAsync(code));

        [HttpGet("{code}/TicketForm")]
        [ProducesResponseType(typeof(ServiceResult<TicketFormDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> TicketForm(string code) => CreateActionResult(await tickets.GetFormAsync(code));

        [HttpPost("{code}/Tickets")]
        [ProducesResponseType(typeof(ServiceResult<TicketCreatedDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateTicket(string code, CreateTicketRequest request) => CreateActionResult(await tickets.CreateAsync(code, request));

        [HttpGet("{code}/Tickets")]
        [ProducesResponseType(typeof(ServiceResult<TicketListDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Tickets(string code, [FromQuery] TicketListQuery query) => CreateActionResult(await ticketList.GetAsync(code, query));

        [HttpGet("{code}/Settings")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Settings(string code) => CreateActionResult(await settings.GetAsync(code));

        [HttpPut("{code}")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Save(string code, SaveProjectRequest request) => CreateActionResult(await settings.SaveProjectAsync(code, request));

        [HttpDelete("{code}")]
        [ProducesResponseType(typeof(ServiceResult<ProjectDeletedDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Delete(string code) => CreateActionResult(await settings.DeleteAsync(code));

        [HttpPut("{code}/Types")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveTypes(string code, SaveProjectTypesRequest request) => CreateActionResult(await settings.SaveTypesAsync(code, request));

        [HttpPut("{code}/Types/{typeId:guid}/Fields")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveTypeFields(string code, Guid typeId, SaveTypeFieldsRequest request) => CreateActionResult(await settings.SaveTypeFieldsAsync(code, typeId, request));

        [HttpPut("{code}/Board")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveBoard(string code, SaveBoardRequest request) => CreateActionResult(await settings.SaveBoardAsync(code, request));

        [HttpPut("{code}/Workflows/{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveWorkflow(string code, Guid id, SaveWorkflowRequest request) => CreateActionResult(await settings.SaveWorkflowAsync(code, id, request));

        /// <summary>A new workflow of the project's own (each type may follow its own, 2026-12-10).</summary>
        [HttpPost("{code}/Workflows")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddWorkflow(string code, NewTemplateRequest request) => CreateActionResult(await settings.AddWorkflowAsync(code, request));

        [HttpDelete("{code}/Workflows/{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> DeleteWorkflow(string code, Guid id) => CreateActionResult(await settings.DeleteWorkflowAsync(code, id));

        [HttpPut("{code}/Types/{typeId:guid}/Workflow")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetTypeWorkflow(string code, Guid typeId, SetTypeWorkflowRequest request) => CreateActionResult(await settings.SetTypeWorkflowAsync(code, typeId, request));

        [HttpPut("{code}/Features")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveFeatures(string code, SaveFeaturesRequest request) => CreateActionResult(await settings.SaveFeaturesAsync(code, request));

        [HttpGet("{code}/Reports")]
        [ProducesResponseType(typeof(ServiceResult<SprintReportDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Reports(string code, [FromQuery] Guid? sprint) => CreateActionResult(await reports.GetAsync(code, sprint));

        // The work reports (2026-12-10, README "To do" 6 C-F): a version's page, the components, time, each person's work, the flow.
        [HttpGet("{code}/Reports/Version")]
        [ProducesResponseType(typeof(ServiceResult<VersionReportDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> VersionReport(string code, [FromQuery] Guid? version) => CreateActionResult(await workReports.VersionAsync(code, version));

        [HttpGet("{code}/Reports/Components")]
        [ProducesResponseType(typeof(ServiceResult<ComponentReportDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ComponentReport(string code) => CreateActionResult(await workReports.ComponentsAsync(code));

        [HttpGet("{code}/Reports/Time")]
        [ProducesResponseType(typeof(ServiceResult<TimeReportDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> TimeReport(string code, [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? group, [FromQuery] Guid? person) =>
            CreateActionResult(await workReports.TimeAsync(code, new WorkReportQuery(from, to, group, person)));

        [HttpGet("{code}/Reports/Time/File")]
        public async Task<IActionResult> TimeReportFile(string code, [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? group,
            [FromQuery] Guid? person, [FromQuery] string? format) =>
            CreateFileResult(await workReports.TimeFileAsync(code, new WorkReportQuery(from, to, group, person), format));

        [HttpGet("{code}/Reports/Performance")]
        [ProducesResponseType(typeof(ServiceResult<PerformanceReportDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> PerformanceReport(string code, [FromQuery] string? from, [FromQuery] string? to) =>
            CreateActionResult(await workReports.PerformanceAsync(code, new WorkReportQuery(from, to)));

        [HttpGet("{code}/Reports/Flow")]
        [ProducesResponseType(typeof(ServiceResult<FlowReportDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> FlowReport(string code, [FromQuery] string? from, [FromQuery] string? to) =>
            CreateActionResult(await workReports.FlowAsync(code, new WorkReportQuery(from, to)));

        [HttpPost("{code}/Tickets/Bulk")]
        [ProducesResponseType(typeof(ServiceResult<TicketBulkDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Bulk(string code, TicketBulkRequest request) => CreateActionResult(await bulk.ChangeAsync(code, request));

        [HttpPost("{code}/Filters")]
        [ProducesResponseType(typeof(ServiceResult<TicketFiltersDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveFilter(string code, SaveTicketFilterRequest request) => CreateActionResult(await filters.SaveAsync(code, request));

        [HttpPut("{code}/Filters/{filterId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketFiltersDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ChangeFilter(string code, Guid filterId, SaveTicketFilterRequest request) => CreateActionResult(await filters.ChangeAsync(code, filterId, request));

        [HttpDelete("{code}/Filters/{filterId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketFiltersDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> DeleteFilter(string code, Guid filterId) => CreateActionResult(await filters.DeleteAsync(code, filterId));

        [HttpGet("{code}/Releases")]
        [ProducesResponseType(typeof(ServiceResult<ProjectReleasesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Releases(string code) => CreateActionResult(await releases.GetAsync(code));

        [HttpPut("{code}/Versions")]
        [ProducesResponseType(typeof(ServiceResult<ProjectReleasesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveVersions(string code, SaveVersionsRequest request) => CreateActionResult(await releases.SaveVersionsAsync(code, request));

        [HttpPut("{code}/Versions/{versionId:guid}/Released")]
        [ProducesResponseType(typeof(ServiceResult<ProjectReleasesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Release(string code, Guid versionId, ReleaseRequest request) => CreateActionResult(await releases.ReleaseAsync(code, versionId, request));

        [HttpPut("{code}/Components")]
        [ProducesResponseType(typeof(ServiceResult<ProjectReleasesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveComponents(string code, SaveComponentsRequest request) => CreateActionResult(await releases.SaveComponentsAsync(code, request));

        [HttpGet("{code}/Permissions")]
        [ProducesResponseType(typeof(ServiceResult<DetailedPermissionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Permissions(string code) => CreateActionResult(await permissions.GetAsync(code));

        [HttpPut("{code}/Permissions/{permission}")]
        [ProducesResponseType(typeof(ServiceResult<DetailedPermissionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetPermission(string code, string permission, SetDetailedPermissionRequest request) =>
            CreateActionResult(await permissions.SetAsync(code, permission, request));

        [HttpPut("{code}/Archived")]
        [ProducesResponseType(typeof(ServiceResult<ProjectSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetArchived(string code, SetArchivedRequest request) => CreateActionResult(await settings.SetArchivedAsync(code, request));
    }
}
