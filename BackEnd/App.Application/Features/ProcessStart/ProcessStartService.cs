using App.Application.Texts;
using System.Text.Json;
using App.Application.Features.Versions;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.DataLists;
using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.Processes;
using FluentValidation;
using System.Net;

namespace App.Application.Features.ProcessStart
{
    /// <summary>The start page of a process: the fields its Start step asks for.</summary>
    public record StartFormDto
    {
        public Guid TemplateId { get; set; }
        /// <summary>
        /// The process's code files not running yet (changed after the running code was built; development
        /// machine only): the screen says so, a value or rule from them does nothing until they run.
        /// </summary>
        public List<string> PendingCode { get; set; } = new();
        /// <summary>Why the process's latest code does not compile ("File.cs(12): message"); the last working code runs.</summary>
        public List<string> CodeErrors { get; set; } = new();
        public string Name { get; set; } = string.Empty;
        /// <summary>A report: opened, never started - the page offers Refresh and Download, no actions.</summary>
        public bool IsReport { get; set; }
        /// <summary>The file formats its lists can be downloaded in (the registered exporters).</summary>
        public List<string> ExportFormats { get; set; } = new();
        public List<PageFieldDto> Fields { get; set; } = new();
        /// <summary>Where the fields sit (the page file for the start, or the automatic layout).</summary>
        public PageDto Page { get; set; } = new();
        /// <summary>The process code narrows the page from the data: ask for a preview when a value changes.</summary>
        public bool HasRules { get; set; }
        /// <summary>The process code failed on this page (the start's own settings are used); for the user.</summary>
        public string? PageProblem { get; set; }
        /// <summary>The Start step's actions (buttons, e.g. "Submit"); empty: a single "Start" button.</summary>
        public List<PageActionDto> Actions { get; set; } = new();
        /// <summary>The buttons on the rows of the page's lists, by the command that answers them (the ones the viewer may use).</summary>
        public Dictionary<string, List<DataListActionDto>> RowActions { get; set; } = new();
        /// <summary>
        /// SDK 1.17 [StartButton]: the page's buttons that start another process (the ones the viewer may use); each fill's
        /// From is the Id of the page's field whose value goes in.
        /// </summary>
        public List<DataListActionDto> StartButtons { get; set; } = new();
    }

    public record ProcessStartedDto
    {
        public Guid InstanceId { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>
    /// Values by field GUID (only the Start step's editable fields are taken). ActionId: the chosen
    /// Start action when the Start step has actions.
    /// </summary>
    /// <summary>TicketKey: the ticket it is started from (ERP-12; the process keeps it), for someone who may work on it.</summary>
    public record StartProcessRequest(Dictionary<Guid, object?>? Values, Guid? ActionId = null, string? TicketKey = null);

    public interface IProcessStartService
    {
        /// <summary>Whether a new process can start now (not who may: that is workflow.start).</summary>
        Task<bool> IsStartableAsync(Guid templateId);
        /// <summary>
        /// Of these row buttons ([RowAction]), the ones the person sees: they may start the target process and it can start
        /// now (as the menu). The one rule for row buttons - list pages and report pages.
        /// </summary>
        Task<List<DataListActionDto>> RowButtonsAsync(IReadOnlyList<ListAction> actions, Guid userId);
        /// <summary>A process's page buttons that start another process ([StartButton], SDK 1.17) the person sees - the same rule.</summary>
        Task<List<DataListActionDto>> StartButtonsAsync(TemplateWorkflow design, Guid userId);
        /// <summary>fill: field GUID -> value (a table: its rows), from a list's button; editable fields only.</summary>
        Task<ServiceResult<StartFormDto>> GetStartFormAsync(Guid templateId, IReadOnlyDictionary<Guid, JsonElement>? fill = null);
        Task<ServiceResult<ProcessStartedDto>> StartAsync(Guid templateId, StartProcessRequest request);
        Task<ServiceResult<PagePreviewDto>> PreviewAsync(Guid templateId, PagePreviewRequest request);
        Task<ServiceResult<List<LookupItemDto>>> LookupAsync(Guid templateId, Guid fieldId, PageLookupRequest request);
        Task<ServiceResult<object?>> CallAsync(Guid templateId, string name, PageCallRequest request);
    }

    /// <summary>The "Start new process" screen: which processes the caller may start, their start form, starting.</summary>
    public class ProcessStartService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        ITemplateWorkflowRepository templateRepository,
        IStartAccess startAccess,
        IProcessCatalog catalog,
        IPageStore pages,
        IPageRules pageRules,
        IDesignVersions versions,
        IProcessCodeState codeState,
        IWorkflowEngine engine,
        App.Application.Features.Projects.IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IGenericRepository<ProjectTicket> ticketRepository,
        IEnumerable<App.Application.Features.Reports.IReportExporter> exporters) : IProcessStartService
    {
        public async Task<bool> IsStartableAsync(Guid templateId)
        {
            // Startable on its active version (none active: not offered), with its code running and a start step.
            var design = (await versions.ActiveAsync(templateId))?.Template;
            return design is not null && !design.Isdeleted && catalog.Check(design).Available
                && design.TemplateWorkflowSteps.Any(s => s.Steptype == WorkflowStepTypes.Start);
        }

        public async Task<List<DataListActionDto>> RowButtonsAsync(IReadOnlyList<ListAction> actions, Guid userId)
        {
            var buttons = new List<DataListActionDto>();
            if (actions.Count == 0)
                return buttons;
            var mayStart = await startAccess.StartableByAsync(actions.Select(a => a.TemplateId).Distinct(), userId);
            var startable = new Dictionary<Guid, bool>();
            foreach (var action in actions)
            {
                if (!mayStart.Contains(action.TemplateId))
                    continue;
                if (!startable.TryGetValue(action.TemplateId, out var now))
                    startable[action.TemplateId] = now = await IsStartableAsync(action.TemplateId);
                if (now)
                    buttons.Add(new DataListActionDto
                    {
                        Label = action.Label,
                        ProcessId = action.TemplateId,
                        When = action.When,
                        Fills = action.Fills.Select(f => new DataListFillDto { FieldId = f.FieldId, ColumnId = f.ColumnId, From = f.From }).ToList()
                    });
            }
            return buttons;
        }

        public async Task<List<DataListActionDto>> StartButtonsAsync(TemplateWorkflow design, Guid userId) =>
            catalog.Check(design).Code is { StartButtons.Count: > 0 } code ? await RowButtonsAsync(code.StartButtons, userId) : [];

        public async Task<ServiceResult<StartFormDto>> GetStartFormAsync(Guid templateId, IReadOnlyDictionary<Guid, JsonElement>? fill = null)
        {
            var run = await versions.ActiveAsync(templateId);
            var design = run?.Template;
            if (design is null || design.Isdeleted)
                return ServiceResult<StartFormDto>.Fail(Text.Of("engine.noActiveVersion"), HttpStatusCode.NotFound);
            if (!await CanStartAsync(templateId))
                return ServiceResult<StartFormDto>.Fail(Text.Of("common.cannotStartProcess"), HttpStatusCode.Forbidden);
            if (!catalog.Check(design).Available)
                return ServiceResult<StartFormDto>.Fail(Text.Of("processStart.unavailable", new { name = design.Name }), HttpStatusCode.Conflict);
            var start = design.TemplateWorkflowSteps.FirstOrDefault(s => s.Steptype == WorkflowStepTypes.Start);
            if (start is null)
                return ServiceResult<StartFormDto>.Fail(Text.Of("engine.noStartStep"));

            // The first request: the process code may fill it ([Defaults]) and narrow it ([FieldStates]).
            var values = FormValues.Parse(null);
            var state = await pageRules.EvaluateAsync(design, start, values, Who(), withDefaults: true);
            // Filled from a list's button: the values the person could type (a value that does not fit is left out), and a
            // filled choice taken as chosen (what comes with it too). Nothing is saved; the person still sends the form.
            if (fill is { Count: > 0 })
            {
                var byId = design.TemplateWorkflowFields.ToDictionary(f => f.Id);
                values.Accept(state.Modes, byId, fill, state.ComputedColumns, catalog.Check(design).Code?.RowIdTables);
                foreach (var fieldId in fill.Keys.Where(state.Lookups.Contains))
                    await pageRules.ChooseAsync(design, start, fieldId, values, Who());
                state = await pageRules.EvaluateAsync(design, start, values, Who(), withDefaults: false);
            }
            var fields = StepPage.Fields(design, state, values);
            // The buttons on the rows its commands answer (a report: from the rows to the work).
            var rowActions = new Dictionary<string, List<DataListActionDto>>();
            if (catalog.Check(design).Code is { } code && currentUser.UserId is Guid viewer)
                foreach (var (command, actions) in code.CommandActions)
                    if (await RowButtonsAsync(actions, viewer) is { Count: > 0 } buttons)
                        rowActions[command] = buttons;
            var startButtons = currentUser.UserId is Guid looking ? await StartButtonsAsync(design, looking) : [];
            return ServiceResult<StartFormDto>.Success(new StartFormDto
            {
                TemplateId = design.Id,
                Name = design.Name,
                IsReport = design.Isreport,
                ExportFormats = exporters.Select(e => e.Format).ToList(),
                PendingCode = codeState.PendingFor(design.Id).ToList(),
                CodeErrors = codeState.ErrorsFor(design.Id).ToList(),
                Fields = fields,
                Page = StepPage.Page(run!.Page(start.Id, pages, withScript: true), design, start.Id, fields),
                HasRules = state.HasRules,
                PageProblem = state.Failure,
                Actions = StepPage.Actions(start, revisit: false),
                RowActions = rowActions,
                StartButtons = startButtons
            });
        }

        // Nothing is saved: the start page as it would be with these values.
        public async Task<ServiceResult<PagePreviewDto>> PreviewAsync(Guid templateId, PagePreviewRequest request)
        {
            var (design, start, run) = await StartOfAsync(templateId);
            if (design is null || start is null)
                return ServiceResult<PagePreviewDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (!await CanStartAsync(templateId))
                return ServiceResult<PagePreviewDto>.Fail(Text.Of("common.cannotStartProcess"), HttpStatusCode.Forbidden);
            var values = FormValues.Parse(null);
            var (state, _) = await pageRules.TakeAsync(design, start, values, StepPage.Values(request.Values), Who());
            var fields = StepPage.Fields(design, state, values);
            return ServiceResult<PagePreviewDto>.Success(new PagePreviewDto
            {
                Fields = fields,
                Page = StepPage.Page(run!.Page(start.Id, pages, withScript: true), design, start.Id, fields),
                PageProblem = state.Failure
            });
        }

        public async Task<ServiceResult<List<LookupItemDto>>> LookupAsync(Guid templateId, Guid fieldId, PageLookupRequest request)
        {
            var (design, start, _) = await StartOfAsync(templateId);
            if (design is null || start is null)
                return ServiceResult<List<LookupItemDto>>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (!await CanStartAsync(templateId))
                return ServiceResult<List<LookupItemDto>>.Fail(Text.Of("common.cannotStartProcess"), HttpStatusCode.Forbidden);
            var values = FormValues.Parse(null);
            await pageRules.TakeAsync(design, start, values, StepPage.Values(request.Values), Who());
            var (items, failure) = await pageRules.LookupAsync(design, start, fieldId, values, request.Query ?? string.Empty, Who());
            return failure is null ? ServiceResult<List<LookupItemDto>>.Success(items) : ServiceResult<List<LookupItemDto>>.Fail(failure);
        }

        // A named command of the start page: only who may start processes (process code reads the product's tables).
        public async Task<ServiceResult<object?>> CallAsync(Guid templateId, string name, PageCallRequest request)
        {
            var (design, start, _) = await StartOfAsync(templateId);
            if (design is null || start is null)
                return ServiceResult<object?>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (!await CanStartAsync(templateId))
                return ServiceResult<object?>.Fail(Text.Of("common.cannotStartProcess"), HttpStatusCode.Forbidden);
            var values = FormValues.Parse(null);
            await pageRules.TakeAsync(design, start, values, StepPage.Values(request.Values), Who());
            var result = await pageRules.CallAsync(design, start, name, values, request.Args, Who());
            return result.Failure is null
                ? ServiceResult<object?>.Success(result.Data)
                : ServiceResult<object?>.Fail(result.Failure, result.NotFound ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest);
        }

        // The gate of everything on the start page that runs process code against the data (the form, its preview, commands, lookups).
        private async Task<bool> CanStartAsync(Guid templateId)
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            // The process's start step says who may start it (its live design).
            return user is { Isdeleted: false } && await startAccess.CanStartAsync(templateId, user.Id);
        }

        // The start step of the version a new request would start on.
        private async Task<(TemplateWorkflow? Design, TemplateWorkflowStep? Start, ProcessDesign? Run)> StartOfAsync(Guid templateId)
        {
            var run = await versions.ActiveAsync(templateId);
            var design = run?.Template;
            if (design is null || design.Isdeleted)
                return (null, null, null);
            return (design, design.TemplateWorkflowSteps.FirstOrDefault(s => s.Steptype == WorkflowStepTypes.Start), run);
        }

        // Before it starts, the requester is the person looking.
        private PageSubject Who() => new(Guid.Empty, currentUser.UserId ?? Guid.Empty, currentUser.UserId ?? Guid.Empty);

        public async Task<ServiceResult<ProcessStartedDto>> StartAsync(Guid templateId, StartProcessRequest request)
        {
            if (currentUser.UserId is not Guid userId)
                return ServiceResult<ProcessStartedDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);

            Guid? ticketId = null;
            if (!string.IsNullOrWhiteSpace(request.TicketKey))
            {
                var (found, problem) = await TicketOfAsync(request.TicketKey, userId);
                if (problem is not null)
                    return ServiceResult<ProcessStartedDto>.Fail(problem, HttpStatusCode.BadRequest);
                ticketId = found;
            }
            var result = await engine.StartAsync(templateId, request.ActionId, StepPage.Values(request.Values), userId, ticketId);
            return result.Succeeded
                ? ServiceResult<ProcessStartedDto>.Success(new ProcessStartedDto { InstanceId = result.InstanceId, Status = result.Status })
                : ServiceResult<ProcessStartedDto>.Fail(result.Error!, result.ErrorStatus);
        }

        // The ticket a process is started from: by its key, in a project the person may work in.
        private async Task<(Guid? TicketId, string? Problem)> TicketOfAsync(string key, Guid userId)
        {
            if (projectAccess.FindTicket(key) is not (App.Domain.Entities.Project project, App.Domain.Entities.ProjectTicket ticket))
                return (null, Text.Of("processStart.ticketNotFound"));
            var user = await userRepository.GetByIdAsync(userId);
            if (user is null || !projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project).CanWork)
                return (null, Text.Of("processStart.cannotWorkOnTicket"));
            return (ticket.Id, null);
        }
    }
}
