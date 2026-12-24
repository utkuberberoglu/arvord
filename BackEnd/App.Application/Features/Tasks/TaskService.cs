using App.Application.Texts;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.Versions;
using FluentValidation;
using System.Net;

namespace App.Application.Features.Tasks
{
    /// <summary>
    /// A task page: the step, its fields (by GUID) and, while it is open, the actions. CanAct is decided
    /// by the assignment rule (AssigneeResolver); the frontend only shows or hides the buttons.
    /// </summary>
    public record TaskDto
    {
        public Guid StepId { get; set; }
        public Guid InstanceId { get; set; }
        /// <summary>The process (its code state is asked for while it compiles).</summary>
        public Guid TemplateId { get; set; }
        /// <summary>The request number people see and type (WorkflowInstances.RequestNumber).</summary>
        public long RequestNumber { get; set; }
        /// <summary>The version the request runs on ("v2"; null: started before versions).</summary>
        public string? Version { get; set; }
        /// <summary>
        /// The process's code files not running yet (changed after the running code was built; development
        /// machine only): the screen says so, a value or rule from them does nothing until they run.
        /// </summary>
        public List<string> PendingCode { get; set; } = new();
        /// <summary>Why the process's latest code does not compile ("File.cs(12): message"); the last working code runs.</summary>
        public List<string> CodeErrors { get; set; } = new();
        public string WorkflowName { get; set; } = string.Empty;
        public string StepName { get; set; } = string.Empty;
        public string InitiatorName { get; set; } = string.Empty;
        public string InstanceStatus { get; set; } = string.Empty;
        public DateTime OpenedAt { get; set; }
        /// <summary>When the step's timer takes its action by itself (null: no timer, or it already tried).</summary>
        public DateTime? TimerAt { get; set; }
        /// <summary>The action the timer takes ("Approve").</summary>
        public string? TimerAction { get; set; }
        /// <summary>The timer tried and could not (why); the step waits for a person.</summary>
        public string? TimerProblem { get; set; }
        /// <summary>Waiting for an action (a Task step, no action yet, process running).</summary>
        public bool IsOpen { get; set; }
        public bool CanAct { get; set; }
        /// <summary>Why nobody can act on the task, or null.</summary>
        public string? ApproverProblem { get; set; }
        public string? ActionName { get; set; }
        public string? ActedByName { get; set; }
        public DateTime? ActedAt { get; set; }
        public List<PageFieldDto> Fields { get; set; } = new();
        /// <summary>Where the fields sit (the page file for this step, or the automatic layout).</summary>
        public PageDto Page { get; set; } = new();
        /// <summary>The process code narrows the page from the data: ask for a preview when a value changes.</summary>
        public bool HasRules { get; set; }
        /// <summary>The process code failed on this page (the step's own settings are used); for the user.</summary>
        public string? PageProblem { get; set; }
        /// <summary>
        /// A submitted step recorded before design versions: shown with today's design and the request's
        /// latest values, so it may differ from what was seen then.
        /// </summary>
        public bool IsApproximate { get; set; }
        public List<PageActionDto> Actions { get; set; } = new();
        /// <summary>Why no action can be taken on it yet (its sub-processes still run), for the user; null when nothing holds it.</summary>
        public string? WaitsFor { get; set; }
        /// <summary>
        /// SDK 1.17 [StartButton]: the page's buttons that start another process (the ones the viewer may use); each fill's
        /// From is the Id of the page's field whose value goes in.
        /// </summary>
        public List<App.Application.Features.DataLists.DataListActionDto> StartButtons { get; set; } = new();
    }

    public record TaskActedDto
    {
        public Guid InstanceId { get; set; }
        /// <summary>The process status afterwards (Running, or Completed when no open task is left).</summary>
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>The chosen action and the values of the fields this step may edit, by field GUID.</summary>
    public record ActOnTaskRequest(Guid ActionId, Dictionary<Guid, object?>? Values);

    public class ActOnTaskRequestValidator : AbstractValidator<ActOnTaskRequest>
    {
        public ActOnTaskRequestValidator()
        {
            RuleFor(x => x.ActionId).NotEmpty().WithMessage(_ => Text.Of("tasks.chooseAction"));
        }
    }

    /// <summary>
    /// What a phone shows for a task's push (PushNotes.NewTask): the process and its number, and the step with who
    /// started it. IsOpen: the task still waits for the caller (otherwise the phone shows nothing new).
    /// </summary>
    public record TaskNoticeDto
    {
        public Guid StepId { get; set; }
        public long RequestNumber { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public bool IsOpen { get; set; }
    }

    public interface ITaskService
    {
        Task<ServiceResult<TaskDto>> GetAsync(Guid stepId);
        /// <summary>
        /// A process's page, what opening a process shows (user decision 2026-11-15; its flow is "View flow"): by its Id or
        /// its number.
        /// </summary>
        Task<ServiceResult<TaskDto>> GetForProcessAsync(Guid? instanceId, long? number);
        Task<ServiceResult<TaskNoticeDto>> NoticeAsync(Guid stepId);
        Task<ServiceResult<TaskActedDto>> ActAsync(Guid stepId, ActOnTaskRequest request);
        Task<ServiceResult<PagePreviewDto>> PreviewAsync(Guid stepId, PagePreviewRequest request);
        Task<ServiceResult<List<LookupItemDto>>> LookupAsync(Guid stepId, Guid fieldId, PageLookupRequest request);
        Task<ServiceResult<object?>> CallAsync(Guid stepId, string name, PageCallRequest request);
    }

    public class TaskService(
        ICurrentUser currentUser,
        IWorkflowStepRepository stepRepository,
        ITemplateWorkflowRepository templateRepository,
        IAssigneeResolver assigneeResolver,
        IPageStore pages,
        IPageRules pageRules,
        IWorkflowEngine engine,
        IRequestAccess access,
        IDesignVersions versions,
        IProcessCodeState codeState,
        App.Application.Features.InstanceFlow.IProcessFamily family,
        IWorkflowInstanceRepository instanceRepository,
        App.Application.Features.Calendar.IWorkingTimes workingTimes,
        App.Application.Features.ProcessStart.IProcessStartService processStart) : ITaskService
    {
        // The page a process opens on: a task of it the caller can act on now; else the task it waits on (read only), the
        // latest opened first; else - it ended, or nothing waits - the last step done, by its action's time (to the second;
        // then the one opened later, then the later in the design: one call opens several rows at the same moment). Every
        // row is a start or a task row, and each has a page.
        public async Task<ServiceResult<TaskDto>> GetForProcessAsync(Guid? instanceId, long? number)
        {
            var id = instanceId ?? (number is long no ? await instanceRepository.FindIdByNumberAsync(no) : null);
            var instance = id is Guid found ? await instanceRepository.GetFlowAsync(found) : null;
            if (instance is null)
                return ServiceResult<TaskDto>.Fail(instanceId is null && number is long missing ? Text.Of("processes.noProcessNumber", new { number = missing }) : Text.Of("common.processNotFound"),
                    HttpStatusCode.NotFound);
            if (!await access.CanReadAsync(instance.Id))
                return ServiceResult<TaskDto>.Fail(Text.Of("common.cannotSeeProcess"), HttpStatusCode.Forbidden);

            var steps = (await versions.OfInstanceAsync(instance.Templateworkflowid, instance.Templateworkflowversionid))?.Template
                .TemplateWorkflowSteps.ToDictionary(s => s.Id) ?? new();
            var rows = instance.WorkflowSteps
                .Where(r => steps.ContainsKey(r.Templateworkflowstepid))
                .OrderByDescending(r => r.Createdat)
                .ThenByDescending(r => steps[r.Templateworkflowstepid].Sortorder)
                .ToList();
            var open = instance.Status == InstanceStatus.Running
                ? rows.Where(r => WorkflowStepTypes.IsOpenTask(r, steps[r.Templateworkflowstepid].Steptype)).ToList()
                : new List<WorkflowStep>();
            WorkflowStep? page = null;
            if (open.Count > 0 && currentUser.UserId is Guid caller)
            {
                var who = await assigneeResolver.LoadAsync(DateTime.UtcNow);
                page = open.FirstOrDefault(r => who.Resolve(steps[r.Templateworkflowstepid], instance.Initiatoruserid, r.Id).CanAct(caller));
            }
            page ??= open.FirstOrDefault()
                ?? rows.Where(r => r.WorkflowStepAction is not null).OrderByDescending(r => r.WorkflowStepAction!.Createdat).FirstOrDefault()
                ?? rows.FirstOrDefault();
            return page is null
                ? ServiceResult<TaskDto>.Fail(Text.Of("tasks.noPageYet"), HttpStatusCode.NotFound)
                : await GetAsync(page.Id);
        }

        public async Task<ServiceResult<TaskDto>> GetAsync(Guid stepId)
        {
            var (row, design, step, run) = await LoadAsync(stepId);
            var instance = row?.WorkflowInstance;
            if (row is null || instance is null || design is null || step is null || run is null)
                return ServiceResult<TaskDto>.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound);
            if (!await access.CanReadAsync(instance.Id))
                return ServiceResult<TaskDto>.Fail(Text.Of("common.cannotSeeProcess"), HttpStatusCode.Forbidden);

            var now = DateTime.UtcNow;
            var isOpen = WorkflowStepTypes.IsOpenTask(row, step.Steptype) && instance.Status == InstanceStatus.Running;
            var resolution = isOpen ? (await assigneeResolver.LoadAsync(now)).Resolve(step, instance.Initiatoruserid, row.Id) : AssigneeResolution.NotNeeded;
            var action = row.WorkflowStepAction;
            var initiator = instance.User;

            // A submitted step is drawn from what it kept (its values, on its request's design), without
            // process code. An open step, and one submitted before step values were kept, run the page rules.
            List<PageFieldDto> fields;
            PageDto page;
            PageState? state = null;
            var submitted = !isOpen && row.Fieldvalues is not null;
            if (submitted)
            {
                (fields, page) = StepView.Of(run, step.Id, FormValues.Parse(row.Fieldvalues), pages);
            }
            else
            {
                var values = FormValues.Parse(instance.Formdata);
                state = await pageRules.EvaluateAsync(design, step, values, Who(row, design), withDefaults: false);
                fields = StepPage.Fields(design, state, values);
                page = StepPage.Page(run.Page(step.Id, pages, withScript: isOpen), design, step.Id, fields);
            }
            var calendar = isOpen && StepTimer.NeedsCalendar(step) ? await workingTimes.CompanyAsync() : null;
            var startButtons = currentUser.UserId is Guid viewer ? await processStart.StartButtonsAsync(design, viewer) : [];

            return ServiceResult<TaskDto>.Success(new TaskDto
            {
                StepId = row.Id,
                InstanceId = instance.Id,
                TemplateId = design.Id,
                RequestNumber = instance.Requestnumber,
                Version = run.Label,
                PendingCode = isOpen ? codeState.PendingFor(design.Id).ToList() : new(),
                CodeErrors = isOpen ? codeState.ErrorsFor(design.Id).ToList() : new(),
                WorkflowName = design.Name,
                StepName = step.Name,
                InitiatorName = initiator is null ? string.Empty : $"{initiator.Firstname} {initiator.Lastname}",
                InstanceStatus = instance.Status.ToString(),
                OpenedAt = row.Createdat,
                TimerAt = isOpen ? StepTimer.FiresAt(row, step, calendar) : null,
                TimerAction = StepTimer.ActionName(step),
                TimerProblem = row.Timerproblem,
                IsOpen = isOpen,
                CanAct = isOpen && currentUser.UserId is Guid userId && resolution.CanAct(userId),
                ApproverProblem = resolution.Problem,
                ActionName = action?.TemplateWorkflowStepAction?.Actionname,
                ActedByName = StepTimer.ActorName(action),
                ActedAt = action is null ? null : action.Createdat,
                Fields = fields,
                Page = page,
                HasRules = isOpen && state is { HasRules: true },
                PageProblem = state?.Failure,
                IsApproximate = !isOpen && !submitted,
                Actions = isOpen ? StepPage.Actions(step, WorkflowStepTypes.IsRevisit(instance.WorkflowSteps, row)) : new(),
                WaitsFor = isOpen ? family.WaitOf(row.Id) : null,
                StartButtons = startButtons
            });
        }

        public async Task<ServiceResult<TaskActedDto>> ActAsync(Guid stepId, ActOnTaskRequest request)
        {
            if (currentUser.UserId is not Guid userId)
                return ServiceResult<TaskActedDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);

            var result = await engine.ActAsync(stepId, request.ActionId, StepPage.Values(request.Values), userId);
            return result.Succeeded
                ? ServiceResult<TaskActedDto>.Success(new TaskActedDto { InstanceId = result.InstanceId, Status = result.Status })
                : ServiceResult<TaskActedDto>.Fail(result.Error!, result.ErrorStatus);
        }

        // Nothing is saved: the page as it would be with these values (hidden/computed fields, layout).
        public async Task<ServiceResult<PagePreviewDto>> PreviewAsync(Guid stepId, PagePreviewRequest request)
        {
            var (row, design, step, run) = await LoadAsync(stepId);
            if (row?.WorkflowInstance is not { } instance || design is null || step is null)
                return ServiceResult<PagePreviewDto>.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound);
            if (!await CanActAsync(row, step, instance))
                return ServiceResult<PagePreviewDto>.Fail(Text.Of("tasks.onlyActorFillsPage"), HttpStatusCode.Forbidden);
            var values = FormValues.Parse(instance.Formdata);
            var (state, _) = await pageRules.TakeAsync(design, step, values, StepPage.Values(request.Values), Who(row, design));
            var fields = StepPage.Fields(design, state, values);
            return ServiceResult<PagePreviewDto>.Success(new PagePreviewDto
            {
                Fields = fields,
                Page = StepPage.Page(run!.Page(step.Id, pages, withScript: true), design, step.Id, fields),
                PageProblem = state.Failure
            });
        }

        public async Task<ServiceResult<List<LookupItemDto>>> LookupAsync(Guid stepId, Guid fieldId, PageLookupRequest request)
        {
            var (row, design, step, run) = await LoadAsync(stepId);
            if (row?.WorkflowInstance is not { } instance || design is null || step is null)
                return ServiceResult<List<LookupItemDto>>.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound);
            if (!await CanActAsync(row, step, instance))
                return ServiceResult<List<LookupItemDto>>.Fail(Text.Of("tasks.onlyActorSeesChoices"), HttpStatusCode.Forbidden);
            var values = FormValues.Parse(instance.Formdata);
            await pageRules.TakeAsync(design, step, values, StepPage.Values(request.Values), Who(row, design));
            var (items, failure) = await pageRules.LookupAsync(design, step, fieldId, values, request.Query ?? string.Empty, Who(row, design));
            return failure is null ? ServiceResult<List<LookupItemDto>>.Success(items) : ServiceResult<List<LookupItemDto>>.Fail(failure);
        }

        // A named command: only who may act on the task now (process code reads the product's tables); one marked
        // [Command(ReadOnly = true)] (SDK 1.17) also anyone who may see the process - it runs without writing.
        public async Task<ServiceResult<object?>> CallAsync(Guid stepId, string name, PageCallRequest request)
        {
            var (row, design, step, run) = await LoadAsync(stepId);
            if (row?.WorkflowInstance is not { } instance || design is null || step is null)
                return ServiceResult<object?>.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound);
            var acts = await CanActAsync(row, step, instance);
            if (!acts && !(pageRules.IsReadOnlyCommand(design, name) && await access.CanReadAsync(instance.Id)))
                return ServiceResult<object?>.Fail(Text.Of("tasks.onlyActorRunsCommands"), HttpStatusCode.Forbidden);
            var values = FormValues.Parse(instance.Formdata);
            // The values typed so far count only from the person who acts; a reader's command sees the process as saved.
            await pageRules.TakeAsync(design, step, values, acts ? StepPage.Values(request.Values) : null, Who(row, design));
            var result = await pageRules.CallAsync(design, step, name, values, request.Args, Who(row, design));
            return result.Failure is null
                ? ServiceResult<object?>.Success(result.Data)
                : ServiceResult<object?>.Fail(result.Failure, result.NotFound ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest);
        }

        public async Task<ServiceResult<TaskNoticeDto>> NoticeAsync(Guid stepId)
        {
            var (row, design, step, _) = await LoadAsync(stepId);
            var instance = row?.WorkflowInstance;
            if (row is null || instance is null || design is null || step is null)
                return ServiceResult<TaskNoticeDto>.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound);
            if (!await access.CanReadAsync(instance.Id))
                return ServiceResult<TaskNoticeDto>.Fail(Text.Of("common.cannotSeeProcess"), HttpStatusCode.Forbidden);
            var initiator = instance.User is { } user ? $"{user.Firstname} {user.Lastname}" : null;
            return ServiceResult<TaskNoticeDto>.Success(new TaskNoticeDto
            {
                StepId = row.Id,
                RequestNumber = instance.Requestnumber,
                Title = Text.Of("tasks.noticeTitle", new { process = design.Name, number = instance.Requestnumber }),
                Body = initiator is null
                    ? Text.Of("tasks.noticeBody", new { step = step.Name })
                    : Text.Of("tasks.noticeBodyStartedBy", new { step = step.Name, initiator }),
                IsOpen = await CanActAsync(row, step, instance)
            });
        }

        // Whether the current user may act on the task now: the gate of everything on the page that
        // runs process code against the data (commands, lookups).
        private async Task<bool> CanActAsync(WorkflowStep row, TemplateWorkflowStep step, WorkflowInstance instance)
        {
            var open = WorkflowStepTypes.IsOpenTask(row, step.Steptype) && instance.Status == InstanceStatus.Running;
            var resolution = open ? (await assigneeResolver.LoadAsync(DateTime.UtcNow)).Resolve(step, instance.Initiatoruserid, row.Id) : AssigneeResolution.NotNeeded;
            return currentUser.UserId is Guid userId && resolution.CanAct(userId);
        }

        // The task's row and the design its request runs on (the version it started on).
        private async Task<(WorkflowStep? Row, TemplateWorkflow? Design, TemplateWorkflowStep? Step, ProcessDesign? Run)> LoadAsync(Guid stepId)
        {
            var row = await stepRepository.GetTaskAsync(stepId);
            var run = row?.WorkflowInstance is { } instance
                ? await versions.OfInstanceAsync(instance.Templateworkflowid, instance.Templateworkflowversionid)
                : null;
            var design = run?.Template;
            return (row, design, design?.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == row!.Templateworkflowstepid), run);
        }

        // Who the page is for: the process's requester, the person looking (or the requester), and the
        // action that brought the request to this row (Arrival).
        private PageSubject Who(WorkflowStep row, TemplateWorkflow design)
        {
            var instance = row.WorkflowInstance!;
            return new(instance.Id, instance.Initiatoruserid, currentUser.UserId ?? instance.Initiatoruserid,
                Arrival.Of(row, instance.WorkflowSteps, design));
        }

        // Stored as UTC but read back as Unspecified; marking UTC gives the JSON a trailing 'Z'.
    }
}
