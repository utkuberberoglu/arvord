using App.Application.Texts;
using App.Application.Features.Reports;
using App.Application.Features.Access;
using App.Domain.Enums;
using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Processes;
using App.Application.Features.Versions;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Designer
{
    /// <summary>The Design screen: processes, their steps, actions and paths, assignment, saving versions.</summary>
    public interface IDesignerService
    {
        Task<ServiceResult<List<DesignSummaryDto>>> GetProcessesAsync();
        Task<ServiceResult<DesignDto>> CreateProcessAsync(SaveProcessRequest request);
        Task<ServiceResult<DesignDto>> GetAsync(Guid templateId);
        Task<ServiceResult<DesignDto>> RenameProcessAsync(Guid templateId, SaveProcessRequest request);
        /// <summary>The design as it is now becomes a version (not chosen: an administrator does that in the process settings).</summary>
        Task<ServiceResult<DesignDto>> SaveVersionAsync(Guid templateId);

        Task<ServiceResult<DesignDto>> SaveStepAsync(Guid stepId, SaveStepRequest request);
        Task<ServiceResult<DesignDto>> DeleteStepAsync(Guid stepId);

        Task<ServiceResult<DesignDto>> AddActionAsync(Guid stepId, SaveActionRequest request);
        Task<ServiceResult<DesignDto>> RenameActionAsync(Guid actionId, SaveActionRequest request);
        Task<ServiceResult<DesignDto>> DeleteActionAsync(Guid actionId);

        /// <summary>Scheduled starts (on the start step; user decision 2026-10-07).</summary>
        Task<ServiceResult<DesignDto>> AddScheduleAsync(Guid stepId, AddScheduleRequest request);
        Task<ServiceResult<DesignDto>> DeleteScheduleAsync(Guid scheduleId);
        /// <summary>Clears the problem that stopped it: it runs again when due.</summary>
        Task<ServiceResult<DesignDto>> RetryScheduleAsync(Guid scheduleId);

        /// <summary>Sub-processes (on a task step; user decision 2026-10-12): the processes the step starts and waits for.</summary>
        Task<ServiceResult<DesignDto>> AddSubProcessAsync(Guid stepId, AddSubProcessRequest request);
        Task<ServiceResult<DesignDto>> DeleteSubProcessAsync(Guid relationId);
        Task<ServiceResult<DesignDto>> SetSubProcessStartAsync(Guid relationId, SetSubProcessStartRequest request);
        Task<ServiceResult<DesignDto>> SetSubProcessesDoneAsync(Guid stepId, SetSubProcessesDoneRequest request);
        /// <summary>A sub-process's start forms code (SDK 1.15): how many start and with what.</summary>
        Task<ServiceResult<ConditionFileDto>> AddSubProcessCodeAsync(Guid relationId);
        ServiceResult OpenSubProcessCode(Guid relationId, OpenConditionRequest request);

        Task<ServiceResult<DesignDto>> AddPathAsync(Guid actionId, AddPathRequest request);
        Task<ServiceResult<DesignDto>> MovePathAsync(Guid transitionId, MovePathRequest request);
        Task<ServiceResult<DesignDto>> DeletePathAsync(Guid transitionId);
        Task<ServiceResult<ConditionFileDto>> AddConditionAsync(Guid transitionId);
        ServiceResult OpenCondition(Guid transitionId, OpenConditionRequest request);
        /// <summary>"Remove condition" (2026-12-02): deletes the path's condition file while it is the designer's untouched skeleton.</summary>
        Task<ServiceResult<DesignDto>> RemoveConditionAsync(Guid transitionId);

        /// <summary>A step's enter / exit code (SDK 1.10): kind is "enter" or "exit".</summary>
        Task<ServiceResult<ConditionFileDto>> AddStepCodeAsync(Guid stepId, string kind);
        ServiceResult OpenStepCode(Guid stepId, string kind, OpenConditionRequest request);

        /// <summary>An action's own [Action] code (the action panel, 2026-12-01): written once, or the file binding it opened.</summary>
        Task<ServiceResult<ConditionFileDto>> AddActionCodeAsync(Guid actionId);
        ServiceResult OpenActionCode(Guid actionId, OpenConditionRequest request);
    }

    // Every change is one request and answers with the whole design, like the organization screen.
    // Requests run on saved versions (IDesignVersions): what a request or a version has cannot be deleted;
    // renaming is always allowed, adding always is.
    public class DesignerService(
        ITemplateWorkflowRepository templateRepository,
        ITemplateWorkflowStepRepository stepRepository,
        ITemplateWorkflowStepActionRepository actionRepository,
        ITemplateWorkflowTransitionRepository pathRepository,
        IGenericRepository<TemplateWorkflowField> fieldRepository,
        IGenericRepository<TemplateWorkflowStepField> stepFieldRepository,
        IGenericRepository<Assignment> assignmentRepository,
        IAssignmentLists assignmentLists,
        IGenericRepository<TemplateWorkflowSchedule> scheduleRepository,
        IGenericRepository<Actor> actorRepository,
        IGenericRepository<TemplateWorkflowGroup> groupRepository,
        IGenericRepository<TemplateWorkflowRelation> relationRepository,
        IStartSchedules startSchedules,
        IWorkflowInstanceRepository instanceRepository,
        IWorkflowStepRepository runtimeStepRepository,
        IWorkflowStepActionRepository runtimeActionRepository,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IAssigneeResolver assigneeResolver,
        IProcessCatalog catalog,
        IProcessCodeWriter conditionFiles,
        ICodeEditors codeEditors,
        IDesignVersions versions,
        IProcessCodeState codeState,
        IDesignAccess designAccess,
        IUnitOfWork unitOfWork,
        App.Application.Features.Calendar.IWorkingTimes workingTimes) : IDesignerService
    {
        // ---- Processes ---------------------------------------------------------------------------

        public async Task<ServiceResult<List<DesignSummaryDto>>> GetProcessesAsync()
        {
            var steps = await stepRepository.GetAllAsync();
            var running = instanceRepository.Where(i => i.Status == InstanceStatus.Running).Select(i => i.Templateworkflowid).ToList();
            var list = new List<DesignSummaryDto>();
            // Only the processes the caller may design (workflow.design per process; administrators all).
            var designable = await designAccess.DesignableAsync();
            var groups = (await groupRepository.GetAllAsync()).ToDictionary(g => g.Id, g => g.Name);
            foreach (var t in (await templateRepository.GetAllAsync()).Where(t => !t.Isdeleted && designable.Contains(t.Id)).OrderBy(t => t.Name))
            {
                // What needs attention: an active process whose code stops it from starting.
                var active = (await versions.ActiveAsync(t.Id))?.Template;
                var check = active is null ? null : catalog.Check(active);
                list.Add(new DesignSummaryDto
                {
                    Id = t.Id,
                    Name = t.Name,
                    Status = t.Status.ToString(),
                    CurrentVersion = versions.CurrentLabelOf(t.Id),
                    LatestVersion = versions.LatestLabelOf(t.Id),
                    Problem = check is { Available: false } ? check.Problems.FirstOrDefault() ?? Text.Of("designer.codeHasProblem") : null,
                    StepCount = steps.Count(s => s.Templateworkflowid == t.Id),
                    RunningCount = running.Count(id => id == t.Id),
                    Group = t.Groupid is Guid group ? groups.GetValueOrDefault(group) : null,
                    IsReport = t.Isreport,
                    IsBackground = t.Isbackground
                });
            }
            return ServiceResult<List<DesignSummaryDto>>.Success(list);
        }

        // A new process is on design, with its start step: the requester's own step.
        public async Task<ServiceResult<DesignDto>> CreateProcessAsync(SaveProcessRequest request)
        {
            var name = request.Name!.Trim();
            if (await templateRepository.AnyAsync(t => t.Name == name))
                return Fail(Text.Of("designer.processNameTaken", new { name }));

            var now = DateTime.UtcNow;
            var template = new TemplateWorkflow { Id = Guid.NewGuid(), Name = name, Status = TemplateStatus.OnDesign, Isdeleted = false, Isreport = request.IsReport, Isbackground = request.IsBackground, Createdat = now };
            await templateRepository.AddAsync(template);
            await stepRepository.AddAsync(new TemplateWorkflowStep
            {
                Id = Guid.NewGuid(),
                Templateworkflowid = template.Id,
                Name = Text.Of("designer.startName"),
                Steptype = WorkflowStepTypes.Start,
                Sortorder = 0,
                Createdat = now,
                // A new process may be started by everyone until its designer says otherwise.
                Assignment = new Assignment { Createdat = now, Assignees = { new Assignee { Assigneetype = "Everyone", Createdat = now } } }
            });
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(template.Id);
        }

        public Task<ServiceResult<DesignDto>> GetAsync(Guid templateId) => BuildAsync(templateId);

        public async Task<ServiceResult<DesignDto>> RenameProcessAsync(Guid templateId, SaveProcessRequest request)
        {
            var template = await templateRepository.GetByIdAsync(templateId);
            if (template is null || template.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var name = request.Name!.Trim();
            if (await templateRepository.AnyAsync(t => t.Name == name && t.Id != templateId))
                return Fail(Text.Of("designer.processNameTaken", new { name }));

            template.Name = name;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(templateId);
        }

        public async Task<ServiceResult<DesignDto>> SaveVersionAsync(Guid templateId)
        {
            var built = await BuildAsync(templateId);
            if (built.IsFail)
                return built;
            // A version is something requests can run on: a design with errors is not saved as one.
            var errors = built.Data.Problems.Where(p => !p.IsWarning).ToList();
            if (errors.Count > 0)
                return Fail(errors.Count > 1
                    ? Text.Of("designer.fixFirstMore", new { problem = errors[0].Message, more = errors.Count - 1 })
                    : Text.Of("designer.fixFirst", new { problem = errors[0].Message }));

            await versions.SaveVersionAsync(templateId);
            return await BuildAsync(templateId);
        }

        // ---- Steps -------------------------------------------------------------------------------

        public async Task<ServiceResult<DesignDto>> SaveStepAsync(Guid stepId, SaveStepRequest request)
        {
            var step = await stepRepository.GetWithAssigneesAsync(stepId);
            if (step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);

            var problem = await AssignAsync(step, request.Assignees);
            // Watchers null: not sent (e.g. a rename), they stay as they are.
            if (problem is null && request.Watchers is not null)
                problem = await WatchAsync(step, request.Watchers);
            if (problem is not null)
                return Fail(problem);

            // The timer takes one of the step's own actions, on a step that waits (Task).
            if (request.TimerActionId is Guid timerAction)
            {
                if (!WorkflowStepTypes.Waits(step.Steptype))
                    return Fail(Text.Of("designer.timerOnlyTask"));
                if (!actionRepository.Where(a => a.Id == timerAction && a.Templateworkflowstepid == step.Id).Any())
                    return Fail(Text.Of("designer.timerActionNotStep"));
            }
            step.Name = request.Name!.Trim();
            step.Timerminutes = request.TimerActionId is null ? null : request.TimerMinutes;
            step.Timeractionid = request.TimerActionId;
            // What the timer counts: as sent, else as it was; a step without a timer counts the clock.
            if (request.TimerActionId is null)
                step.Timercounts = TimerCounts.Clock;
            else if (Enum.TryParse<TimerCounts>(request.TimerCounts, out var counts))
                step.Timercounts = counts;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(step.Templateworkflowid);
        }

        public async Task<ServiceResult<DesignDto>> DeleteStepAsync(Guid stepId)
        {
            var step = await stepRepository.GetWithAssigneesAsync(stepId);
            if (step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (step.Steptype == WorkflowStepTypes.Start)
                return Fail(Text.Of("designer.startNotDeleted"));
            if (await runtimeStepRepository.AnyAsync(r => r.Templateworkflowstepid == stepId))
                return Fail(Text.Of("designer.stepUsed", new { step = step.Name }));
            if (versions.HolderOf(step.Templateworkflowid, stepId) is string heldBy)
                return Fail(Text.Of("designer.stepInVersion", new { version = heldBy, step = step.Name }));

            var paths = pathRepository.Where(p => p.Fromstepid == stepId || p.Tostepid == stepId).ToList();
            var pathIds = paths.Select(p => p.Id).ToList();
            if (await runtimeStepRepository.AnyAsync(r => r.Templateworkflowtransitionid != null && pathIds.Contains(r.Templateworkflowtransitionid.Value)))
                return Fail(Text.Of("designer.stepPathUsed", new { step = step.Name }));

            foreach (var path in paths)
                pathRepository.Delete(path);
            foreach (var action in actionRepository.Where(a => a.Templateworkflowstepid == stepId).ToList())
                actionRepository.Delete(action);
            // Its lists go with it (their assignees with them).
            foreach (var list in new[] { step.Assignment, step.WatchAssignment }.OfType<Assignment>())
                assignmentRepository.Delete(list);
            foreach (var shown in stepFieldRepository.Where(r => r.Templateworkflowstepid == stepId).ToList())
                stepFieldRepository.Delete(shown); // and how it showed each field
            foreach (var started in relationRepository.Where(r => r.Parenttemplateworkflowstepid == stepId).ToList())
                relationRepository.Delete(started); // and the sub-processes it starts
            stepRepository.Delete(step);
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(step.Templateworkflowid);
        }

        // ---- Actions -----------------------------------------------------------------------------

        public async Task<ServiceResult<DesignDto>> AddActionAsync(Guid stepId, SaveActionRequest request)
        {
            var step = await stepRepository.GetByIdAsync(stepId);
            if (step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (ReportRules.Shaping((await templateRepository.GetByIdAsync(step.Templateworkflowid))!) is string report)
                return Fail(report);

            var name = request.Name!.Trim();
            var existing = actionRepository.Where(a => a.Templateworkflowstepid == stepId).ToList();
            if (existing.Any(a => a.Actionname == name))
                return Fail(Text.Of("designer.stepHasAction", new { step = step.Name, name }));

            await actionRepository.AddAsync(new TemplateWorkflowStepAction
            {
                Id = Guid.NewGuid(),
                Templateworkflowstepid = stepId,
                Actionname = name,
                Hideonfirstvisit = request.HideOnFirstVisit ?? false,
                Hideonrevisit = request.HideOnRevisit ?? false,
                Sortorder = existing.Count == 0 ? 1 : existing.Max(a => a.Sortorder) + 1,
                Createdat = DateTime.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(step.Templateworkflowid);
        }

        public async Task<ServiceResult<DesignDto>> RenameActionAsync(Guid actionId, SaveActionRequest request)
        {
            var action = await actionRepository.GetByIdAsync(actionId);
            if (action is null)
                return Fail(Text.Of("common.actionNotFound"), HttpStatusCode.NotFound);
            var name = request.Name!.Trim();
            if (await actionRepository.AnyAsync(a => a.Templateworkflowstepid == action.Templateworkflowstepid && a.Actionname == name && a.Id != actionId))
                return Fail(Text.Of("designer.thisStepHasAction", new { name }));
            var hideFirst = request.HideOnFirstVisit ?? action.Hideonfirstvisit;
            var hideAgain = request.HideOnRevisit ?? action.Hideonrevisit;
            if (hideFirst && hideAgain)
                return Fail(Text.Of("designer.actionAlwaysHidden"));
            action.Hideonfirstvisit = hideFirst;
            action.Hideonrevisit = hideAgain;

            action.Actionname = name;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(await TemplateOfStepAsync(action.Templateworkflowstepid));
        }

        public async Task<ServiceResult<DesignDto>> DeleteActionAsync(Guid actionId)
        {
            var action = await actionRepository.GetByIdAsync(actionId);
            if (action is null)
                return Fail(Text.Of("common.actionNotFound"), HttpStatusCode.NotFound);
            if (await runtimeActionRepository.AnyAsync(a => a.Templateworkflowstepactionid == actionId))
                return Fail(Text.Of("designer.actionUsed", new { action = action.Actionname }));
            if (await scheduleRepository.AnyAsync(s => s.Templateworkflowstepactionid == actionId))
                return Fail(Text.Of("designer.actionScheduled", new { action = action.Actionname }));
            if (await relationRepository.AnyAsync(r => r.Startactionid == actionId))
                return Fail(Text.Of("designer.actionStartsSubProcess", new { action = action.Actionname }));
            var templateId = await TemplateOfStepAsync(action.Templateworkflowstepid);
            if (versions.HolderOf(templateId, actionId) is string heldBy)
                return Fail(Text.Of("designer.actionInVersion", new { version = heldBy, action = action.Actionname }));

            var paths = pathRepository.Where(p => p.Templateworkflowstepactionid == actionId).ToList();
            var pathIds = paths.Select(p => p.Id).ToList();
            if (await runtimeStepRepository.AnyAsync(r => r.Templateworkflowtransitionid != null && pathIds.Contains(r.Templateworkflowtransitionid.Value)))
                return Fail(Text.Of("designer.actionPathUsed", new { action = action.Actionname }));

            foreach (var path in paths)
                pathRepository.Delete(path);
            // The step's action after its sub-processes: a person acts again.
            if (await stepRepository.GetByIdAsync(action.Templateworkflowstepid) is { } owner && owner.Subprocessesdoneactionid == actionId)
                owner.Subprocessesdoneactionid = null;
            actionRepository.Delete(action);
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(templateId);
        }

        // ---- Paths -------------------------------------------------------------------------------

        // A path leaves from an action: to an existing step, or to a new step created with it.
        public async Task<ServiceResult<DesignDto>> AddPathAsync(Guid actionId, AddPathRequest request)
        {
            var action = await actionRepository.GetByIdAsync(actionId);
            if (action is null)
                return Fail(Text.Of("common.actionNotFound"), HttpStatusCode.NotFound);
            var from = (await stepRepository.GetByIdAsync(action.Templateworkflowstepid))!;
            if (ReportRules.Shaping((await templateRepository.GetByIdAsync(from.Templateworkflowid))!) is string report)
                return Fail(report);
            var now = DateTime.UtcNow;

            Guid toStepId;
            if (request.ToStepId is Guid existingId)
            {
                if (await TargetProblemAsync(action, from, existingId, null) is { } problem)
                    return problem;
                toStepId = existingId;
            }
            else
            {
                var type = request.NewStepType ?? WorkflowStepTypes.Task; // the actions say what it is for
                if (type != WorkflowStepTypes.Task)
                    return Fail(Text.Of("designer.newStepIsTask"));

                var siblings = stepRepository.Where(s => s.Templateworkflowid == from.Templateworkflowid).ToList();
                var created = new TemplateWorkflowStep
                {
                    Id = Guid.NewGuid(),
                    Templateworkflowid = from.Templateworkflowid,
                    Name = request.NewStepName!.Trim(),
                    Steptype = type,
                    Sortorder = siblings.Max(s => s.Sortorder) + 1,
                    Createdat = now
                };
                // Who does it can be chosen with the step or later in its panel.
                var problem = await AssignAsync(created, request.Assignees);
                if (problem is not null)
                    return Fail(problem);
                // The process's fields show on the new step as on any later step (FieldModes.DefaultFor).
                foreach (var field in fieldRepository.Where(f => f.Templateworkflowid == from.Templateworkflowid && !f.Isdeleted && f.Parentfieldid == null).ToList())
                    created.TemplateWorkflowStepFields.Add(new TemplateWorkflowStepField
                    {
                        Templateworkflowstepid = created.Id,
                        Templateworkflowfieldid = field.Id,
                        Mode = FieldModes.DefaultFor(type),
                        Createdat = now
                    });
                await stepRepository.AddAsync(created);
                toStepId = created.Id;
            }

            await pathRepository.AddAsync(new TemplateWorkflowTransition
            {
                Id = Guid.NewGuid(),
                Fromstepid = from.Id,
                Tostepid = toStepId,
                Templateworkflowstepactionid = actionId,
                Createdat = now
            });
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(from.Templateworkflowid);
        }

        // A path keeps its action and its GUID (so its C# condition stays with it); only where it
        // leads changes. A path processes have used is history and cannot move.
        public async Task<ServiceResult<DesignDto>> MovePathAsync(Guid transitionId, MovePathRequest request)
        {
            var path = await pathRepository.GetByIdAsync(transitionId);
            if (path is null)
                return Fail(Text.Of("common.pathNotFound"), HttpStatusCode.NotFound);
            if (request.ToStepId is not Guid toStepId)
                return Fail(Text.Of("designer.choosePathTarget"));
            if (toStepId == path.Tostepid)
                return await BuildAsync(await TemplateOfStepAsync(path.Fromstepid));
            if (await runtimeStepRepository.AnyAsync(r => r.Templateworkflowtransitionid == transitionId))
                return Fail(Text.Of("designer.pathUsedNotMoved"));
            if (path.Templateworkflowstepactionid is not Guid actionId)
                return Fail(Text.Of("designer.automaticPathNotMoved"));

            var action = (await actionRepository.GetByIdAsync(actionId))!;
            var from = (await stepRepository.GetByIdAsync(path.Fromstepid))!;
            if (await TargetProblemAsync(action, from, toStepId, transitionId) is { } problem)
                return problem;

            path.Tostepid = toStepId;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(from.Templateworkflowid);
        }

        // Where a path of this action may lead: a step of the same process, and not a step the action already leads to
        // (other than the path being moved). The start is allowed: it goes back to the requester to revise and send
        // again. So is the action's own step (2026-12-01): someone took the action, so the step opens again for its
        // next round (a revisit) - only an automatic path back to its own step is refused (DesignCheck), and a path
        // made here always has an action.
        private async Task<ServiceResult<DesignDto>?> TargetProblemAsync(
            TemplateWorkflowStepAction action, TemplateWorkflowStep from, Guid toStepId, Guid? movingPathId)
        {
            var target = await stepRepository.GetByIdAsync(toStepId);
            if (target is null || target.Templateworkflowid != from.Templateworkflowid)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (await pathRepository.AnyAsync(p => p.Templateworkflowstepactionid == action.Id && p.Tostepid == toStepId && p.Id != movingPathId))
                return Fail(Text.Of("designer.actionLeadsThere", new { action = action.Actionname, step = target.Name }));
            return null;
        }

        public async Task<ServiceResult<DesignDto>> DeletePathAsync(Guid transitionId)
        {
            var path = await pathRepository.GetByIdAsync(transitionId);
            if (path is null)
                return Fail(Text.Of("common.pathNotFound"), HttpStatusCode.NotFound);
            if (await runtimeStepRepository.AnyAsync(r => r.Templateworkflowtransitionid == transitionId))
                return Fail(Text.Of("designer.pathUsedNotDeleted"));
            var templateId = await TemplateOfStepAsync(path.Fromstepid);
            if (versions.HolderOf(templateId, transitionId) is string heldBy)
                return Fail(Text.Of("designer.pathInVersion", new { version = heldBy }));
            pathRepository.Delete(path);
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(templateId);
        }

        // Writes the condition skeleton (Development only); the condition runs as soon as it compiles (LiveProcessCode).
        public async Task<ServiceResult<ConditionFileDto>> AddConditionAsync(Guid transitionId)
        {
            if (!conditionFiles.Enabled)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("designer.devOnlyConditions"), HttpStatusCode.NotFound);
            var path = await pathRepository.GetByIdAsync(transitionId);
            if (path is null)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.pathNotFound"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(await TemplateOfStepAsync(path.Fromstepid));
            if (design is null)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);

            var written = conditionFiles.Write(design, path);
            if (written.Error is not null)
                return ServiceResult<ConditionFileDto>.Fail(written.Error);
            var built = await BuildAsync(design.Id);
            return ServiceResult<ConditionFileDto>.Success(new ConditionFileDto { Path = written.Path!, Design = built.Data });
        }

        // Opens the path's own condition file (never any other file) in the chosen editor.
        public ServiceResult OpenCondition(Guid transitionId, OpenConditionRequest request)
        {
            if (conditionFiles.FindFile(transitionId) is not string file)
                return ServiceResult.Fail(Text.Of("designer.noConditionFile"), HttpStatusCode.NotFound);
            if (request.Editor is not string editor || !codeEditors.Available.Contains(editor))
                return ServiceResult.Fail(Text.Of("common.chooseEditor"));
            return codeEditors.Open(editor, file) is string problem ? ServiceResult.Fail(problem) : ServiceResult.Success(HttpStatusCode.NoContent);
        }

        // Deletes the path's condition file (Development only) while it is still a skeleton the designer wrote and holds nothing
        // else; the path is followed every time once the code compiles again. One changed by hand is the developer's to remove.
        public async Task<ServiceResult<DesignDto>> RemoveConditionAsync(Guid transitionId)
        {
            if (!conditionFiles.Enabled)
                return Fail(Text.Of("designer.devOnlyRemoveConditions"), HttpStatusCode.NotFound);
            var path = await pathRepository.GetByIdAsync(transitionId);
            if (path is null)
                return Fail(Text.Of("common.pathNotFound"), HttpStatusCode.NotFound);
            if (conditionFiles.RemoveCondition(transitionId) is string why)
                return Fail(why);
            return await BuildAsync(await TemplateOfStepAsync(path.Fromstepid));
        }

        // Writes the step's enter or exit code skeleton (Development only; Steps/On<Step>Enter|Exit.cs); it
        // runs as soon as it compiles.
        public async Task<ServiceResult<ConditionFileDto>> AddStepCodeAsync(Guid stepId, string kind)
        {
            if (!conditionFiles.Enabled)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("designer.devOnlyStepCode"), HttpStatusCode.NotFound);
            if (ExitOf(kind) is not bool exit)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("designer.stepCodeKind"));
            var design = await templateRepository.GetDesignAsync(await TemplateOfStepAsync(stepId));
            var step = design?.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == stepId);
            if (design is null || step is null)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);

            var written = conditionFiles.WriteStepCode(design, step, exit);
            if (written.Error is not null)
                return ServiceResult<ConditionFileDto>.Fail(written.Error);
            var built = await BuildAsync(design.Id);
            return ServiceResult<ConditionFileDto>.Success(new ConditionFileDto { Path = written.Path!, Design = built.Data });
        }

        // Opens the step's own enter or exit code file (never any other file) in the chosen editor.
        public ServiceResult OpenStepCode(Guid stepId, string kind, OpenConditionRequest request)
        {
            if (ExitOf(kind) is not bool exit || conditionFiles.FindStepCode(stepId, exit) is not string file)
                return ServiceResult.Fail(Text.Of("designer.noStepCode"), HttpStatusCode.NotFound);
            if (request.Editor is not string editor || !codeEditors.Available.Contains(editor))
                return ServiceResult.Fail(Text.Of("common.chooseEditor"));
            return codeEditors.Open(editor, file) is string problem ? ServiceResult.Fail(problem) : ServiceResult.Success(HttpStatusCode.NoContent);
        }

        private static bool? ExitOf(string kind) => kind.ToLowerInvariant() switch { "enter" => false, "exit" => true, _ => null };

        // ---- An action's own code (the action panel, 2026-12-01) ----------------------------------------

        // Writes the action's [Action] skeleton (Development only; Saves/On<Step><Action>.cs) unless a file already binds the
        // action - that one is answered; it runs as soon as it compiles, before the step's Post-work ([StepExit]).
        public async Task<ServiceResult<ConditionFileDto>> AddActionCodeAsync(Guid actionId)
        {
            if (!conditionFiles.Enabled)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("designer.devOnlyActionCode"), HttpStatusCode.NotFound);
            var found = await actionRepository.GetByIdAsync(actionId);
            if (found is null)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.actionNotFound"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(await TemplateOfStepAsync(found.Templateworkflowstepid));
            var step = design?.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == found.Templateworkflowstepid);
            var action = step?.TemplateWorkflowStepActions.FirstOrDefault(a => a.Id == actionId);
            if (design is null || step is null || action is null)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.actionNotFound"), HttpStatusCode.NotFound);

            var written = conditionFiles.WriteActionCode(design, step, action);
            if (written.Error is not null)
                return ServiceResult<ConditionFileDto>.Fail(written.Error);
            var built = await BuildAsync(design.Id);
            return ServiceResult<ConditionFileDto>.Success(new ConditionFileDto { Path = written.Path!, Design = built.Data });
        }

        // Opens the action's code file (the first file binding it; never any other file) in the chosen editor.
        public ServiceResult OpenActionCode(Guid actionId, OpenConditionRequest request)
        {
            if (conditionFiles.FindActionCode(actionId) is not string file)
                return ServiceResult.Fail(Text.Of("designer.noActionCode"), HttpStatusCode.NotFound);
            if (request.Editor is not string editor || !codeEditors.Available.Contains(editor))
                return ServiceResult.Fail(Text.Of("common.chooseEditor"));
            return codeEditors.Open(editor, file) is string problem ? ServiceResult.Fail(problem) : ServiceResult.Success(HttpStatusCode.NoContent);
        }

        // ---- Sub-processes (user decision 2026-10-12) ------------------------------------------------

        // A task step starts them when a request arrives at it, and takes no action until they have finished.
        public async Task<ServiceResult<DesignDto>> AddSubProcessAsync(Guid stepId, AddSubProcessRequest request)
        {
            var step = await stepRepository.GetByIdAsync(stepId);
            if (step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (!WorkflowStepTypes.Waits(step.Steptype))
                return Fail(Text.Of("designer.subProcessesOnlyTask"));
            var process = await templateRepository.GetByIdAsync(request.ProcessId);
            if (process is null || process.Isdeleted)
                return Fail(Text.Of("designer.chooseStartedProcess"));
            if (ReportRules.Starting(process) is string report)
                return Fail(report);
            if (await relationRepository.AnyAsync(r => r.Parenttemplateworkflowstepid == stepId && r.Childtemplateworkflowid == process.Id))
                return Fail(Text.Of("designer.alreadyStarts", new { step = step.Name, process = process.Name }));

            await relationRepository.AddAsync(new TemplateWorkflowRelation
            {
                Id = Guid.NewGuid(), // its process code is tied to this Id; never reused
                Parenttemplateworkflowstepid = stepId,
                Childtemplateworkflowid = process.Id
            });
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(step.Templateworkflowid);
        }

        // Saved versions keep their own copy: requests running on them still start it.
        public async Task<ServiceResult<DesignDto>> DeleteSubProcessAsync(Guid relationId)
        {
            if (await relationRepository.GetByIdAsync(relationId) is not { } relation)
                return Fail(Text.Of("common.subProcessNotFound"), HttpStatusCode.NotFound);
            var templateId = await TemplateOfStepAsync(relation.Parenttemplateworkflowstepid);
            relationRepository.Delete(relation);
            // Its last sub-process gone, the step no longer moves on by itself: a person acts.
            if (await stepRepository.GetByIdAsync(relation.Parenttemplateworkflowstepid) is { Subprocessesdoneactionid: not null } step
                && !await relationRepository.AnyAsync(r => r.Parenttemplateworkflowstepid == step.Id && r.Id != relation.Id))
                step.Subprocessesdoneactionid = null;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(templateId);
        }

        // The started process's start action, for a start with several (2026-11-15): one of its start step's actions offered
        // the first time; null - its start's one action.
        public async Task<ServiceResult<DesignDto>> SetSubProcessStartAsync(Guid relationId, SetSubProcessStartRequest request)
        {
            if (await relationRepository.GetByIdAsync(relationId) is not { } relation)
                return Fail(Text.Of("common.subProcessNotFound"), HttpStatusCode.NotFound);
            if (request.ActionId is Guid actionId && !StartActionsOf([relation.Childtemplateworkflowid]).Any(a => a.Action.Id == actionId))
                return Fail(Text.Of("designer.chooseStartAction"));
            relation.Startactionid = request.ActionId;
            relationRepository.Update(relation);
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(await TemplateOfStepAsync(relation.Parenttemplateworkflowstepid));
        }

        // The action a step takes by itself once the sub-processes it started have all finished (2026-11-15): one of its own
        // actions, on a step that starts sub-processes; null - a person acts.
        public async Task<ServiceResult<DesignDto>> SetSubProcessesDoneAsync(Guid stepId, SetSubProcessesDoneRequest request)
        {
            var step = await stepRepository.GetByIdAsync(stepId);
            if (step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (request.ActionId is Guid actionId)
            {
                if (!await relationRepository.AnyAsync(r => r.Parenttemplateworkflowstepid == stepId))
                    return Fail(Text.Of("designer.moveOnOnlyWithSubProcesses"));
                if (!actionRepository.Where(a => a.Id == actionId && a.Templateworkflowstepid == stepId).Any())
                    return Fail(Text.Of("designer.actionNotStep"));
            }
            step.Subprocessesdoneactionid = request.ActionId;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(step.Templateworkflowid);
        }

        // The start actions of processes, offered the first time (a start action hidden then cannot start anything), in order,
        // each with its process (the rows are read without their step).
        private List<(Guid ProcessId, TemplateWorkflowStepAction Action)> StartActionsOf(IReadOnlyCollection<Guid> processIds) =>
            actionRepository.Where(a => processIds.Contains(a.TemplateWorkflowStep!.Templateworkflowid) && a.TemplateWorkflowStep.Steptype == WorkflowStepTypes.Start)
                .OrderBy(a => a.Sortorder)
                .Select(a => new { a.TemplateWorkflowStep!.Templateworkflowid, Action = a })
                .AsEnumerable()
                .Where(x => x.Action.ShownOn(revisit: false))
                .Select(x => (x.Templateworkflowid, x.Action))
                .ToList();

        // Its start forms code (SDK 1.15): how many start and with what. Written once, on a development machine.
        public async Task<ServiceResult<ConditionFileDto>> AddSubProcessCodeAsync(Guid relationId)
        {
            if (!conditionFiles.Enabled)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("designer.devOnlySubProcessCode"), HttpStatusCode.NotFound);
            if (await relationRepository.GetByIdAsync(relationId) is not { } relation)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.subProcessNotFound"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(await TemplateOfStepAsync(relation.Parenttemplateworkflowstepid));
            var step = design?.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == relation.Parenttemplateworkflowstepid);
            var child = await templateRepository.GetDesignAsync(relation.Childtemplateworkflowid);
            if (design is null || step is null || child is null)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("common.subProcessNotFound"), HttpStatusCode.NotFound);
            // The code answers the started process's start forms: that process needs a form class (it has one once it has code).
            if (catalog.Check(child).Code?.FormType?.FullName is not string childForm)
                return ServiceResult<ConditionFileDto>.Fail(Text.Of("designer.childHasNoCode", new { process = child.Name }));

            var written = conditionFiles.WriteSubProcessCode(design, step, relation.Id, child.Name, childForm);
            if (written.Error is not null)
                return ServiceResult<ConditionFileDto>.Fail(written.Error);
            var built = await BuildAsync(design.Id);
            return ServiceResult<ConditionFileDto>.Success(new ConditionFileDto { Path = written.Path!, Design = built.Data });
        }

        // Opens that code's own file (never any other file) in the chosen editor.
        public ServiceResult OpenSubProcessCode(Guid relationId, OpenConditionRequest request)
        {
            if (conditionFiles.FindSubProcessCode(relationId) is not string file)
                return ServiceResult.Fail(Text.Of("designer.noSubProcessCode"), HttpStatusCode.NotFound);
            if (request.Editor is not string editor || !codeEditors.Available.Contains(editor))
                return ServiceResult.Fail(Text.Of("common.chooseEditor"));
            return codeEditors.Open(editor, file) is string problem ? ServiceResult.Fail(problem) : ServiceResult.Success(HttpStatusCode.NoContent);
        }

        // ---- Shared ------------------------------------------------------------------------------

        // Replaces the step's targets: who does it (Task) or, on the start, who may start the process.
        private async Task<string?> AssignAsync(TemplateWorkflowStep step, List<AssigneeRequest>? requested)
        {
            requested ??= [];
            var isStart = step.Steptype == WorkflowStepTypes.Start;
            if (requested.Count > 0 && !isStart && !WorkflowStepTypes.Waits(step.Steptype))
                return Text.Of("designer.assignOnlyTask");
            var (list, problem) = await assignmentLists.ReplaceAsync(step.Assignment, requested, isStart ? AssigneeTypes.Start : AssigneeTypes.Step,
                isStart ? Text.Of("designer.startAssignees")
                    : Text.Of("designer.unknownAssignment"));
            if (problem is not null)
                return problem;
            step.Assignment = list;
            return null;
        }

        // Replaces the step's watchers (Task; user decision 2026-10-07): the same targets as assignees but
        // Everyone, who cannot act on it and follow it.
        private async Task<string?> WatchAsync(TemplateWorkflowStep step, List<AssigneeRequest>? requested)
        {
            requested ??= [];
            if (requested.Count > 0 && !WorkflowStepTypes.Waits(step.Steptype))
                return Text.Of("designer.watchersOnlyTask");
            var (list, problem) = await assignmentLists.ReplaceAsync(step.WatchAssignment, requested, AssigneeTypes.Step, Text.Of("designer.unknownWatcher"));
            if (problem is not null)
                return problem;
            step.WatchAssignment = list;
            return null;
        }

        private async Task<Guid> TemplateOfStepAsync(Guid stepId) =>
            (await stepRepository.GetByIdAsync(stepId))?.Templateworkflowid ?? Guid.Empty;

        // ---- Scheduled starts ----------------------------------------------------------------------

        public async Task<ServiceResult<DesignDto>> AddScheduleAsync(Guid stepId, AddScheduleRequest request)
        {
            var step = await stepRepository.GetByIdAsync(stepId);
            if (step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (step.Steptype != WorkflowStepTypes.Start)
                return Fail(Text.Of("designer.schedulesOnlyStart"));
            if (ReportRules.Starting((await templateRepository.GetByIdAsync(step.Templateworkflowid))!) is string report)
                return Fail(report);
            if (!Enum.TryParse<ScheduleRepeat>(request.Repeat, out var repeat) || !Enum.IsDefined(repeat))
                return Fail(Text.Of("designer.chooseRepeat"));
            var onDayOff = OnNonWorkingDay.Run;
            if (request.OnNonWorkingDay is not null && (!Enum.TryParse(request.OnNonWorkingDay, out onDayOff) || onDayOff.ToString() != request.OnNonWorkingDay))
                return Fail(Text.Of("designer.chooseDayOff"));
            var now = DateTime.UtcNow;
            var startsAt = request.StartsAt.Kind == DateTimeKind.Local ? request.StartsAt.ToUniversalTime() : DateTime.SpecifyKind(request.StartsAt, DateTimeKind.Utc);
            if (startsAt <= now)
                return Fail(Text.Of("designer.firstRunFuture"));

            // It is recorded as who started the process on the start action it takes: the start needs one.
            var actions = actionRepository.Where(a => a.Templateworkflowstepid == stepId).ToList();
            if (actions.Count == 0)
                return Fail(Text.Of("designer.startNeedsActionForSchedule"));
            var action = request.ActionId is Guid chosen ? actions.FirstOrDefault(a => a.Id == chosen) : actions.Count == 1 ? actions[0] : null;
            if (action is null)
                return Fail(Text.Of("designer.chooseScheduleAction"));

            // On behalf of someone who may start it: a designer cannot start processes as anyone.
            var design = await templateRepository.GetDesignAsync(step.Templateworkflowid);
            var start = design?.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == stepId);
            var assignees = await assigneeResolver.LoadAsync(now);
            if (start is null || !assignees.CanStart(start, request.OnBehalfOfUserId))
                return Fail(Text.Of("designer.chooseStarter"));

            await scheduleRepository.AddAsync(new TemplateWorkflowSchedule
            {
                Actor = Actor.ForSchedule(now), // the schedule's Id comes from its actor
                Templateworkflowstepactionid = action.Id,
                Onbehalfofuserid = request.OnBehalfOfUserId,
                Repeat = repeat,
                Startsat = startsAt,
                Onnonworkingday = onDayOff,
                Createdat = now
            });
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(step.Templateworkflowid);
        }

        // Its actor stays while processes it started point to it (who started them stays on record).
        public async Task<ServiceResult<DesignDto>> DeleteScheduleAsync(Guid scheduleId)
        {
            if (await scheduleRepository.GetByIdAsync(scheduleId) is not { } schedule)
                return Fail(Text.Of("common.scheduleNotFound"), HttpStatusCode.NotFound);
            var templateId = await TemplateOfActionAsync(schedule.Templateworkflowstepactionid);
            scheduleRepository.Delete(schedule);
            if (!await runtimeActionRepository.AnyAsync(a => a.Actorid == scheduleId) && await actorRepository.GetByIdAsync(scheduleId) is { } actor)
                actorRepository.Delete(actor);
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(templateId);
        }

        public async Task<ServiceResult<DesignDto>> RetryScheduleAsync(Guid scheduleId)
        {
            if (await scheduleRepository.GetByIdAsync(scheduleId) is not { } schedule)
                return Fail(Text.Of("common.scheduleNotFound"), HttpStatusCode.NotFound);
            schedule.Problem = null;
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(await TemplateOfActionAsync(schedule.Templateworkflowstepactionid));
        }

        private async Task<Guid> TemplateOfActionAsync(Guid actionId) =>
            (await actionRepository.GetByIdAsync(actionId)) is { } action ? await TemplateOfStepAsync(action.Templateworkflowstepid) : Guid.Empty;

        // The start step's schedules as the designer shows them; and who they may run on behalf of.
        private async Task<(List<FlowScheduleDto> Schedules, List<PersonOptionDto> Starters)> SchedulesAsync(TemplateWorkflow design, Assignees assignees, List<User> users, DateTime now)
        {
            var start = design.TemplateWorkflowSteps.FirstOrDefault(s => s.Steptype == WorkflowStepTypes.Start);
            if (start is null)
                return ([], []);
            var actions = start.TemplateWorkflowStepActions.ToDictionary(a => a.Id);
            var actionIds = actions.Keys.ToList();
            var schedules = scheduleRepository.Where(s => actionIds.Contains(s.Templateworkflowstepactionid)).OrderBy(s => s.Createdat).ToList();
            var last = await startSchedules.LastRunsAsync(schedules.Select(s => s.Id).ToList());
            var calendar = schedules.Count > 0 ? await workingTimes.CompanyAsync() : null;
            var names = users.ToDictionary(u => u.Id, u => $"{u.Firstname} {u.Lastname}");
            var list = schedules.Select(s =>
            {
                DateTime? lastRun = last.TryGetValue(s.Id, out var at) ? at : null;
                return new FlowScheduleDto
                {
                    Id = s.Id,
                    Repeat = s.Repeat.ToString(),
                    StartsAt = DateTime.SpecifyKind(s.Startsat, DateTimeKind.Utc),
                    NextRunAt = s.Problem is null ? StartSchedule.Next(s, calendar!, lastRun, now) : null,
                    OnNonWorkingDay = s.Onnonworkingday.ToString(),
                    LastRunAt = lastRun,
                    OnBehalfOfUserId = s.Onbehalfofuserid,
                    OnBehalfOfName = names.GetValueOrDefault(s.Onbehalfofuserid, Text.Of("designer.deletedPerson")),
                    ActionId = s.Templateworkflowstepactionid,
                    ActionName = actions.TryGetValue(s.Templateworkflowstepactionid, out var a) ? a.Actionname : string.Empty,
                    Problem = s.Problem
                };
            }).ToList();
            var starters = assignees.PeopleOf(start.Assignees)
                .OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                .Select(u => new PersonOptionDto { Id = u.Id, Name = $"{u.Firstname} {u.Lastname}", Detail = u.Email })
                .ToList();
            return (list, starters);
        }

        private async Task<ServiceResult<DesignDto>> BuildAsync(Guid templateId)
        {
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);

            var users = (await userRepository.GetAllAsync()).Where(u => !u.Isdeleted).ToList();
            var positions = (await positionRepository.GetAllAsync()).Where(p => !p.Isdeleted).ToList();
            var departments = (await departmentRepository.GetAllAsync()).Where(d => !d.Isdeleted).ToList();
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);

            var nodes = DesignFlow.Nodes(design, assignees, catalog.HasStepCode, conditionFiles.FindStepCode, catalog.HasActionCode, conditionFiles.FindActionCode);
            var edges = DesignFlow.Edges(design, catalog.HasCondition, conditionFiles.FindFile, conditionFiles.IsUntouchedCondition);
            var (schedules, starters) = await SchedulesAsync(design, assignees, users, DateTime.UtcNow);
            if (nodes.FirstOrDefault(n => n.StepType == WorkflowStepTypes.Start) is { } startNode)
                startNode.Schedules = schedules;
            // A task step's sub-processes: the processes it starts, by name; whether each can start today, its start action
            // (chosen when it starts in several ways), and its code.
            var processes = (await templateRepository.GetAllAsync()).ToDictionary(t => t.Id);
            var childIds = design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowRelations).Select(r => r.Childtemplateworkflowid).Distinct().ToList();
            var startActions = StartActionsOf(childIds).GroupBy(a => a.ProcessId, a => a.Action).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var step in design.TemplateWorkflowSteps.Where(s => s.TemplateWorkflowRelations.Count > 0))
                if (nodes.FirstOrDefault(n => n.TemplateStepId == step.Id) is { } node)
                    node.SubProcesses = step.TemplateWorkflowRelations
                        .Select(r => (Relation: r, Process: processes.GetValueOrDefault(r.Childtemplateworkflowid)))
                        .OrderBy(x => x.Process?.Name)
                        .Select(x => (x.Relation, x.Process, Starts: startActions.GetValueOrDefault(x.Relation.Childtemplateworkflowid) ?? []))
                        .Select(x => new FlowSubProcessDto
                        {
                            Id = x.Relation.Id,
                            ProcessId = x.Relation.Childtemplateworkflowid,
                            Name = x.Process?.Name ?? Text.Of("designer.deletedProcess"),
                            Problem = x.Process is null || x.Process.Isdeleted ? Text.Of("designer.childDeleted")
                                : x.Process.Status != TemplateStatus.Active ? Text.Of("designer.childNotTaking")
                                : x.Relation.Startactionid is Guid chosen && !x.Starts.Any(a => a.Id == chosen) ? Text.Of("designer.childStartActionGone")
                                : x.Relation.Startactionid is null && x.Starts.Count > 1 ? Text.Of("designer.childSeveralWays")
                                : null,
                            StartActionId = x.Relation.Startactionid,
                            StartActions = x.Starts.Select(a => new FlowActionDto { ActionId = a.Id, Name = a.Actionname }).ToList(),
                            HasCode = catalog.HasSubProcessCode(x.Relation.Id),
                            CodeFile = conditionFiles.FindSubProcessCode(x.Relation.Id)
                        }).ToList();

            return ServiceResult<DesignDto>.Success(new DesignDto
            {
                Id = design.Id,
                State = versions.StateOf(design),
                PendingCode = codeState.PendingFor(design.Id).ToList(),
                CodeErrors = codeState.ErrorsFor(design.Id).ToList(),
                Name = design.Name,
                IsReport = design.Isreport,
                RunningCount = instanceRepository.Where(i => i.Templateworkflowid == templateId && i.Status == InstanceStatus.Running).Count(),
                Nodes = nodes,
                Edges = edges,
                Problems = DesignCheck.Run(design, assignees, conditionFiles, catalog, codeState),
                CanWriteConditions = conditionFiles.Enabled,
                Editors = codeEditors.Available.ToList(),
                Targets = assignees.Choices(users, positions, departments, ["Everyone", .. AssigneeTypes.Step, .. AssigneeTypes.Start]),
                Starters = starters,
                Processes = processes.Values.Where(t => !t.Isdeleted && !t.Isreport).OrderBy(t => t.Name)
                    .Select(t => new ProcessOptionDto { Id = t.Id, Name = t.Name }).ToList()
            });
        }

        private static ServiceResult<DesignDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<DesignDto>.Fail(message, status);
    }
}
