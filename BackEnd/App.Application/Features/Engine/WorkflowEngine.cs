using App.Domain.Enums;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Pages;
using App.Application.Features.Processes;
using App.Application.Features.Versions;
using App.Application.Texts;
using App.Domain.Entities;
using App.Sdk;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Reflection;
using System.Text.Json;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// Runs processes (README decision 2): starting one and acting on a task. Everything the engine
    /// does for one call is written in one transaction, so a call either happens fully or not at
    /// all; a failure anywhere (a rule, a handler, process code) saves nothing. Calls on one
    /// running process run one after another: each takes the process's lock first and reads its rows after it.
    /// </summary>
    public interface IWorkflowEngine
    {
        /// <summary>
        /// actionId: the Start step's chosen action when it has actions; null when it moves on by itself. ticketId: the
        /// ticket it is started from (checked by the caller), kept on the process.
        /// </summary>
        Task<EngineResult> StartAsync(Guid templateId, Guid? actionId, IReadOnlyDictionary<Guid, JsonElement>? values, Guid actorId, Guid? ticketId = null);
        Task<EngineResult> ActAsync(Guid stepId, Guid actionId, IReadOnlyDictionary<Guid, JsonElement>? values, Guid actorId);

        /// <summary>
        /// The step's timer takes its action (StepTimer; the timer runner calls it once it is due), the way a person's
        /// action is taken, credited to the Timer actor; nobody submits values. Failing with Conflict: try again later
        /// (done meanwhile, the process code is unavailable, someone acted at the same moment); any other failure is why
        /// the timer cannot act (StepTimers records it).
        /// </summary>
        Task<EngineResult> TimerActAsync(Guid stepId);

        /// <summary>
        /// A step that moves on by itself once the sub-processes it started have all finished takes its action
        /// (TemplateWorkflowSteps.SubProcessesDoneActionId, 2026-11-15; the timer runner calls it for ISubProcessSteps'
        /// due steps), the way a person's action is taken, credited to the Sub-processes actor; nobody submits values.
        /// Failing with Conflict: try again later; any other failure is why it cannot act (recorded as a timer's is).
        /// </summary>
        Task<EngineResult> SubProcessesDoneActAsync(Guid stepId);

        /// <summary>
        /// A scheduled start starts its process (the timer runner calls it once due): on behalf of its person, who must
        /// still be allowed to start it, taking its start action, credited to the schedule. Failing with Conflict: try
        /// again later (removed, the process not taking requests, its code unavailable); any other failure is why it
        /// cannot start (StartSchedules records it and it stops).
        /// </summary>
        Task<EngineResult> ScheduledStartAsync(Guid scheduleId);

        /// <summary>
        /// Cancels a running request (an administrator's, actorId; the caller checks): it becomes Cancelled and its open
        /// tasks leave every list, since a task is open only while its request runs. Its running sub-processes are
        /// cancelled with it, and theirs (user decision 2026-10-12). Each one's process code [Cancelled] (SDK 1.17) runs
        /// first, the process before its sub-processes, in the cancel's transaction: a refusal or a failure cancels none of
        /// them and is the answer's error. A process without it is cancelled with no process code called.
        /// </summary>
        Task<EngineResult> CancelAsync(Guid instanceId, Guid actorId);
    }

    /// <summary>
    /// Error is a message for the user (plain English); Status is the process status afterwards. Opened and Closed: the
    /// task rows the call opened (its sub-processes' too) and the ones it closed - who may act on them is told after the
    /// call (TaskNews).
    /// </summary>
    public sealed record EngineResult(Guid InstanceId, string Status, string? Error, HttpStatusCode ErrorStatus)
    {
        public bool Succeeded => Error is null;

        public IReadOnlyList<Guid> Opened { get; init; } = [];
        public IReadOnlyList<Guid> Closed { get; init; } = [];

        public static EngineResult Ok(WorkflowInstance instance) => new(instance.Id, instance.Status.ToString(), null, HttpStatusCode.OK);

        public static EngineResult Fail(string error, HttpStatusCode status = HttpStatusCode.BadRequest) => new(Guid.Empty, string.Empty, error, status);
    }

    public class WorkflowEngine(
        ITemplateWorkflowRepository templateRepository,
        IWorkflowInstanceRepository instanceRepository,
        IWorkflowStepRepository stepRepository,
        IWorkflowStepActionRepository stepActionRepository,
        IGenericRepository<Actor> actorRepository,
        IGenericRepository<TemplateWorkflowSchedule> scheduleRepository,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IAssigneeResolver assigneeResolver,
        IStartAccess startAccess,
        IProcessCatalog catalog,
        IPageRules pageRules,
        IProcessDataStore dataStore,
        IProductTables tables,
        IDesignVersions versions,
        IAppLocks locks,
        IUnitOfWork unitOfWork,
        ILogger<WorkflowEngine> logger,
        Calendar.IWorkingTimes workingTimes,
        ITaskPeople taskPeople) : IWorkflowEngine
    {
        public async Task<EngineResult> StartAsync(Guid templateId, Guid? actionId, IReadOnlyDictionary<Guid, JsonElement>? values, Guid actorId, Guid? ticketId = null)
        {
            var actor = await userRepository.GetByIdAsync(actorId);
            if (actor is null || actor.Isdeleted)
                return EngineResult.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            if (!await startAccess.CanStartAsync(templateId, actor.Id))
                return EngineResult.Fail(Text.Of("common.cannotStartProcess"), HttpStatusCode.Forbidden);
            return await BeginAsync(templateId, actionId, values, actor, actor.Id, organization => organization.Describe(actor), DateTime.UtcNow, ticketId: ticketId);
        }

        public async Task<EngineResult> ScheduledStartAsync(Guid scheduleId)
        {
            var found = scheduleRepository.Where(s => s.Id == scheduleId)
                .Select(s => new
                {
                    Schedule = s,
                    TemplateId = s.TemplateWorkflowStepAction!.TemplateWorkflowStep!.Templateworkflowid,
                    Status = s.TemplateWorkflowStepAction.TemplateWorkflowStep.TemplateWorkflow!.Status
                })
                .FirstOrDefault();
            if (found is null)
                return EngineResult.Fail(Text.Of("common.scheduleNotFound"), HttpStatusCode.Conflict); // removed meanwhile
            if (found.Status != TemplateStatus.Active)
                return EngineResult.Fail(Text.Of("engine.notTakingRequests"), HttpStatusCode.Conflict); // resumes with it
            var person = await userRepository.GetByIdAsync(found.Schedule.Onbehalfofuserid);
            if (person is null || person.Isdeleted)
                return EngineResult.Fail(Text.Of("engine.onBehalfOfDeleted"));
            if (!await startAccess.CanStartAsync(found.TemplateId, person.Id))
                return EngineResult.Fail(Text.Of("engine.personCannotStart", new { name = $"{person.Firstname} {person.Lastname}" }));
            return await BeginAsync(found.TemplateId, found.Schedule.Templateworkflowstepactionid, null, person, scheduleId,
                _ => StartSchedule.Person(scheduleId), DateTime.UtcNow, scheduled: true);
        }

        // Starting a process - by a person, by a schedule on someone's behalf (initiator), or by a step of another
        // process as its sub-process (sub) - the same way: the active version, the start's page and validation,
        // process code, the paths; one transaction (a sub-process joins its parent's).
        private async Task<EngineResult> BeginAsync(Guid templateId, Guid? actionId, IReadOnlyDictionary<Guid, JsonElement>? values,
            User initiator, Guid actorId, Func<OrganizationView, PersonInfo> describe, DateTime now, bool scheduled = false,
            SubStart? sub = null, StartBudget? budget = null, Guid? ticketId = null)
        {
            budget ??= new StartBudget();
            // A new request starts on the process's active version and finishes on it.
            var active = await versions.ActiveAsync(templateId);
            var design = active?.Template;
            if (design is null || design.Isdeleted)
                return EngineResult.Fail(Text.Of("engine.noActiveVersion"), scheduled ? HttpStatusCode.Conflict : HttpStatusCode.BadRequest);
            if (App.Application.Features.Reports.ReportRules.Starting(design) is string report)
                return EngineResult.Fail(report);
            var check = catalog.Check(design);
            if (!check.Available)
                return Unavailable(design, check);
            var start = design.TemplateWorkflowSteps.FirstOrDefault(s => s.Steptype == WorkflowStepTypes.Start);
            if (start is null)
                return EngineResult.Fail(Text.Of("engine.noStartStep"));

            if (sub is not null)
            {
                // Nobody chooses at run time how a sub-process starts: the action its parent's design chose
                // (TemplateWorkflowRelations.StartActionId, 2026-11-15), else its start's one action (none when it has none).
                var offered = start.TemplateWorkflowStepActions.Where(a => a.ShownOn(revisit: false)).ToList();
                if (sub.Relation.Startactionid is Guid chosen)
                {
                    if (!offered.Any(a => a.Id == chosen))
                        return EngineResult.Fail(Text.Of("engine.subStartActionNotOffered"));
                    actionId = chosen;
                }
                else
                {
                    if (offered.Count > 1)
                        return EngineResult.Fail(Text.Of("engine.subStartsSeveralWays", new { actions = string.Join(", ", offered.Select(a => a.Actionname)) }));
                    actionId = offered.FirstOrDefault()?.Id;
                }
            }

            // A Start step with actions (e.g. "Submit") is the requester's own step: one must be chosen.
            // Without actions it moves on by itself along its automatic paths. A schedule always takes an action:
            // that is where it is recorded as who started the process.
            // Starting is the first visit of the start: actions hidden the first time are not offered.
            var startAction = start.TemplateWorkflowStepActions.FirstOrDefault(a => a.Id == actionId && a.ShownOn(revisit: false));
            if (start.TemplateWorkflowStepActions.Count > 0 && startAction is null)
                return EngineResult.Fail(scheduled ? Text.Of("engine.scheduledStartActionGone") : Text.Of("engine.chooseHowToStart"));
            if (start.TemplateWorkflowStepActions.Count == 0 && actionId is not null)
                return EngineResult.Fail(scheduled ? Text.Of("engine.scheduledStartNoAction") : Text.Of("engine.startsWithoutAction"));

            // The page rules (the step's modes narrowed by the process code) decide what is taken.
            var form = FormValues.Parse(null);
            if (sub?.Form is { } given)
            {
                // The start form its parent's code gave ([SubProcess]): kept whole, as what an action handler sets is - its grid
                // rows with new Ids, a list from elsewhere (FormValues, rule 3).
                if (check.Code?.FormType is not { } formType || !formType.IsInstanceOfType(given))
                    return EngineResult.Fail(Text.Of("engine.subFormWrongType", new { given = given.GetType().Name, takes = check.Code?.FormType?.Name ?? Text.Of("engine.subFormNone") }));
                form.FromForm(check.Code, given, Fields(design), newRowIds: true);
            }
            var who = new PageSubject(Guid.Empty, initiator.Id, actorId);
            var (state, errors) = await pageRules.TakeAsync(design, start, form, values, who);
            errors.AddRange(await pageRules.ValidateAsync(design, start, form, who, startAction?.Id));
            if (errors.Count > 0)
                return EngineResult.Fail(string.Join(" ", errors));

            var instance = new WorkflowInstance
            {
                Id = Guid.NewGuid(),
                Templateworkflowid = design.Id,
                Initiatoruserid = initiator.Id,
                Status = InstanceStatus.Running,
                Startedat = now,
                Templateworkflowversionid = active!.Version!.Id,
                Parentworkflowstepid = sub?.Row.Id,
                Projectticketid = ticketId
            };
            // The process's data writes (handlers) and the engine's save share one transaction.
            await using var transaction = await dataStore.BeginAsync();
            var run = await NewRunAsync(design, check.Code, instance, form, describe, now);
            // The request and its start row are saved before any process code runs (SDK 1.14), so the data its
            // handlers write may point to them (RunStepId, InstanceId); the transaction still keeps all or nothing.
            var startRow = run.Open(start, null);
            await instanceRepository.AddAsync(instance);
            await unitOfWork.SaveChangesAsync();
            try
            {
                run.Leave(startRow, startAction);
                if (startAction is not null)
                {
                    var taken = new WorkflowStepAction
                    {
                        Id = Guid.NewGuid(),
                        Templateworkflowstepactionid = startAction.Id,
                        Actorid = actorId,
                        Createdat = now
                    };
                    startRow.WorkflowStepAction = taken;
                    startRow.Workflowstepactionid = taken.Id;
                }
                run.Advance(startRow, startAction?.Id);
            }
            catch (EngineFailure failure)
            {
                return EngineResult.Fail(failure.Message);
            }
            run.Finish();
            instance.Formdata = form.ToJson();
            // The submitted step keeps its values (after the handlers).
            StepRecord.Write(startRow, design, state, form);

            // Rows made after the first save are added explicitly (as in TakeAsync).
            if (startRow.WorkflowStepAction is not null)
                await stepActionRepository.AddAsync(startRow.WorkflowStepAction);
            foreach (var added in run.NewRows.Where(r => r != startRow))
                await stepRepository.AddAsync(added);
            await unitOfWork.SaveChangesAsync();
            var opened = OpenedBy(run, design);
            if (await StartSubProcessesAsync(run, initiator.Id, actorId, describe, now, budget, opened) is string problem)
                return EngineResult.Fail(problem); // not committed: undone
            await transaction.CommitAsync();
            return EngineResult.Ok(instance) with { Opened = opened };
        }

        // The sub-processes this call's new task rows start (Run.Starts), once those rows are saved and inside the call's
        // transaction: each starts as a person's request does, on behalf of the starter - the person whose action led to
        // the step - and credited to the call's actor. One that cannot start fails the whole call: nothing is kept.
        // opened: gets the task rows the sub-processes open.
        private async Task<string?> StartSubProcessesAsync(Run run, Guid starterId, Guid actorId, Func<OrganizationView, PersonInfo> describe,
            DateTime now, StartBudget budget, List<Guid> opened)
        {
            if (run.Starts.Count == 0)
                return null;
            var starter = await userRepository.GetByIdAsync(starterId);
            if (starter is null)
                return Text.Of("engine.subStarterDeleted");
            foreach (var start in run.Starts)
            {
                if (--budget.Left < 0)
                    return Text.Of("engine.subProcessesWithoutEnd");
                var result = await BeginAsync(start.Relation.Childtemplateworkflowid, null, null, starter, actorId, describe, now, sub: start, budget: budget);
                if (!result.Succeeded)
                {
                    var name = (await templateRepository.GetByIdAsync(start.Relation.Childtemplateworkflowid))?.Name;
                    return name is null
                        ? Text.Of("engine.stepSubProcessNotStarted", new { error = result.Error })
                        : Text.Of("engine.subProcessNotStarted", new { name, error = result.Error });
                }
                opened.AddRange(result.Opened);
            }
            return null;
        }

        public async Task<EngineResult> ActAsync(Guid stepId, Guid actionId, IReadOnlyDictionary<Guid, JsonElement>? values, Guid actorId)
        {
            var actor = await userRepository.GetByIdAsync(actorId);
            if (actor is null || actor.Isdeleted)
                return EngineResult.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            await using var transaction = await dataStore.BeginAsync();
            var (task, problem) = await TaskAsync(stepId);
            if (problem is not null)
                return problem;
            var now = DateTime.UtcNow; // after the lock: the rows this call opens are newer than the last call's
            var action = task!.Offered(actionId);
            if (action is null)
                return EngineResult.Fail(Text.Of("engine.actionNotOffered"));
            var assignees = await assigneeResolver.LoadAsync(now);
            if (!assignees.Resolve(task.Step, task.Instance.Initiatoruserid, task.Row.Id).CanAct(actor.Id))
                return EngineResult.Fail(Text.Of("engine.notAllowedToAct"), HttpStatusCode.Forbidden);
            return await TakeAsync(task, action, values, actor.Id, actor.Id, organization => organization.Describe(actor), now, transaction);
        }

        public async Task<EngineResult> TimerActAsync(Guid stepId)
        {
            await using var transaction = await dataStore.BeginAsync();
            var (task, problem) = await TaskAsync(stepId);
            if (problem is not null)
                return problem with { ErrorStatus = HttpStatusCode.Conflict }; // done meanwhile, or the process ended
            var now = DateTime.UtcNow;
            var calendar = StepTimer.NeedsCalendar(task!.Step) ? await workingTimes.CompanyAsync() : null;
            if (StepTimer.FiresAt(task.Row, task.Step, calendar) is not DateTime due || due > now)
                return EngineResult.Fail(Text.Of("engine.timerNotDue"), HttpStatusCode.Conflict);
            var action = task.Offered(task.Step.Timeractionid!.Value);
            if (action is null)
                return EngineResult.Fail(NotOfferedOnThisVisit(task));
            var timer = actorRepository.Where(a => a.Actortype == ActorType.Timer).Select(a => a.Id).First();
            // The timer is nobody: what its action starts (sub-processes) starts for the request's initiator.
            return await TakeAsync(task, action, null, timer, task.Instance.Initiatoruserid, _ => StepTimer.Person(timer), now, transaction);
        }

        public async Task<EngineResult> SubProcessesDoneActAsync(Guid stepId)
        {
            await using var transaction = await dataStore.BeginAsync();
            var (task, problem) = await TaskAsync(stepId);
            if (problem is not null)
                return problem with { ErrorStatus = HttpStatusCode.Conflict }; // done meanwhile, or the process ended
            if (task!.Step.Subprocessesdoneactionid is not Guid actionId || task.Step.TemplateWorkflowRelations.Count == 0)
                return EngineResult.Fail(Text.Of("engine.noMoveOnAfterSubProcesses"), HttpStatusCode.Conflict);
            if (instanceRepository.Where(SubProcessWait.RunningOf(task.Row.Id)).Any())
                return EngineResult.Fail(Text.Of("engine.subProcessesNotFinished"), HttpStatusCode.Conflict);
            var action = task.Offered(actionId);
            if (action is null)
                return EngineResult.Fail(NotOfferedOnThisVisit(task));
            // The sub-processes are nobody: what the action starts (sub-processes) starts for the request's initiator.
            return await TakeAsync(task, action, null, Actor.SubProcessesId, task.Instance.Initiatoruserid, _ => SubProcessWait.Person, DateTime.UtcNow, transaction);
        }

        // Why the timer's or the sub-processes' action cannot be taken: it is not offered on this visit of the step.
        private static string NotOfferedOnThisVisit(OpenTask task) =>
            WorkflowStepTypes.IsRevisit(task.Instance.WorkflowSteps, task.Row)
                ? Text.Of("engine.actionNotOfferedAgain")
                : Text.Of("engine.actionNotOfferedFirstTime");

        // A waiting task and the design it runs on (its process's own version).
        private sealed record OpenTask(WorkflowStep Row, WorkflowInstance Instance, TemplateWorkflow Design, TemplateWorkflowStep Step)
        {
            /// <summary>The action, when it is offered on this visit (first or again).</summary>
            public TemplateWorkflowStepAction? Offered(Guid actionId) => Step.TemplateWorkflowStepActions
                .FirstOrDefault(a => a.Id == actionId && a.ShownOn(WorkflowStepTypes.IsRevisit(Instance.WorkflowSteps, Row)));
        }

        // Inside the caller's transaction: the process's lock first, then its rows as they are now - another call may have
        // just acted on another of its tasks (the last ones of two parallel branches) or cancelled it.
        private async Task<(OpenTask? Task, EngineResult? Problem)> TaskAsync(Guid stepId)
        {
            if (stepRepository.Where(r => r.Id == stepId).Select(r => (Guid?)r.Workflowinstanceid).FirstOrDefault() is not Guid instanceId)
                return (null, EngineResult.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound));
            await LockAsync(instanceId);
            var instance = await instanceRepository.GetForEngineAsync(instanceId);
            var row = instance?.WorkflowSteps.FirstOrDefault(r => r.Id == stepId);
            if (instance is null || row is null)
                return (null, EngineResult.Fail(Text.Of("common.taskNotFound"), HttpStatusCode.NotFound));
            // Taken already (also by a call this one waited for, which may have finished the process with it): a conflict,
            // as a second action at the same moment always was.
            if (row.Workflowstepactionid is not null)
                return (null, EngineResult.Fail(Text.Of("engine.taskAlreadyDone"), HttpStatusCode.Conflict));
            if (instance.Status != InstanceStatus.Running)
                return (null, EngineResult.Fail(Text.Of("engine.processFinished")));
            var design = (await versions.OfInstanceAsync(instance.Templateworkflowid, instance.Templateworkflowversionid))?.Template;
            var step = design?.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == row.Templateworkflowstepid);
            if (design is null || step is null || !WorkflowStepTypes.IsOpenTask(row, step.Steptype))
                return (null, EngineResult.Fail(Text.Of("engine.taskAlreadyDone")));
            return (new OpenTask(row, instance, design, step), null);
        }

        // Taking an action - a person's or the timer's, the same way: the page's values, validation, process code,
        // the paths; one transaction, the caller's (begun before the task was read, under the process's lock).
        // Someone else taking the same task at the same moment undoes this one.
        // starterId: the person the sub-processes of the steps this action opens start for.
        private async Task<EngineResult> TakeAsync(OpenTask task, TemplateWorkflowStepAction action, IReadOnlyDictionary<Guid, JsonElement>? values,
            Guid actorId, Guid starterId, Func<OrganizationView, PersonInfo> describe, DateTime now, IProcessDataTransaction transaction)
        {
            var (row, instance, design, step) = task;
            // A step that started sub-processes takes no action until they have all finished (completed or cancelled).
            var running = instanceRepository.Where(SubProcessWait.RunningOf(row.Id))
                .OrderBy(i => i.Requestnumber).Select(i => i.Requestnumber).ToList();
            if (running.Count > 0)
                return EngineResult.Fail(SubProcessWait.Message(running), HttpStatusCode.Conflict);
            var check = catalog.Check(design);
            if (!check.Available)
                return Unavailable(design, check);

            var form = FormValues.Parse(instance.Formdata);
            // The page rules see the step as its page showed it: the same arrival (from the rows already read, no query).
            var who = new PageSubject(instance.Id, instance.Initiatoruserid, actorId, Arrival.Of(row, instance.WorkflowSteps, design));
            var (state, errors) = await pageRules.TakeAsync(design, step, form, values, who);
            errors.AddRange(await pageRules.ValidateAsync(design, step, form, who, action.Id));
            if (errors.Count > 0)
                return EngineResult.Fail(string.Join(" ", errors));

            var run = await NewRunAsync(design, check.Code, instance, form, describe, now);
            try
            {
                run.Leave(row, action);

                var taken = new WorkflowStepAction
                {
                    Id = Guid.NewGuid(),
                    Templateworkflowstepactionid = action.Id,
                    Actorid = actorId,
                    Createdat = now
                };
                row.WorkflowStepAction = taken;
                row.Workflowstepactionid = taken.Id;

                run.Advance(row, action.Id);
            }
            catch (EngineFailure failure)
            {
                return EngineResult.Fail(failure.Message);
            }
            run.Finish();
            instance.Formdata = form.ToJson();
            StepRecord.Write(row, design, state, form);

            // New rows carry their own GUIDs; added through a tracked instance EF would take them
            // for existing rows (and UPDATE nothing), so they are added explicitly.
            await stepActionRepository.AddAsync(row.WorkflowStepAction!);
            foreach (var added in run.NewRows)
                await stepRepository.AddAsync(added);
            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (ConcurrentChangeException)
            {
                return EngineResult.Fail(Text.Of("engine.someoneElseDidIt"), HttpStatusCode.Conflict); // not committed: undone
            }
            var opened = OpenedBy(run, design);
            if (await StartSubProcessesAsync(run, starterId, actorId, describe, now, new StartBudget(), opened) is string problem)
                return EngineResult.Fail(problem); // not committed: undone
            await transaction.CommitAsync();
            return EngineResult.Ok(instance) with { Opened = opened, Closed = [row.Id] };
        }

        public async Task<EngineResult> CancelAsync(Guid instanceId, Guid actorId)
        {
            await using var transaction = await dataStore.BeginAsync();
            await LockAsync(instanceId);
            var instance = await instanceRepository.GetForEngineAsync(instanceId);
            if (instance is null)
                return EngineResult.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (instance.Status != InstanceStatus.Running)
                return EngineResult.Fail(Text.Of("engine.processFinished"));
            var now = DateTime.UtcNow;
            // Its running sub-processes are cancelled with it, and theirs: each has one parent, the step row that started it.
            // A parent's lock is taken before its children's, and an action holds only its own process's (the sub-processes
            // it starts are new): no two calls ever wait for each other's locks in a circle.
            var family = new List<(WorkflowInstance Instance, bool WithParent)>();
            var cancelling = new Queue<(WorkflowInstance Instance, bool WithParent)>([(instance, false)]);
            while (cancelling.TryDequeue(out var next))
            {
                family.Add(next);
                var rows = next.Instance.WorkflowSteps.Select(r => (Guid?)r.Id).ToList();
                var children = instanceRepository.Where(i => rows.Contains(i.Parentworkflowstepid) && i.Status == InstanceStatus.Running)
                    .Select(i => i.Id).ToList();
                foreach (var childId in children)
                {
                    await LockAsync(childId);
                    // Read after its lock: it may have finished while this call waited for it.
                    if (await instanceRepository.GetForEngineAsync(childId) is { Status: InstanceStatus.Running } child)
                        cancelling.Enqueue((child, true));
                }
            }
            // Each one's process code ([Cancelled], SDK 1.17), the process before its sub-processes, before anything is
            // changed: a refusal or a failure cancels none of them, and nothing their code wrote is kept (not committed).
            OrganizationView? organization = null;
            foreach (var (current, withParent) in family)
                if (await CancelCodeAsync(current, withParent, actorId, now, async () => organization ??= await OrganizationAsync()) is EngineResult refused)
                    return refused;
            var closed = new List<Guid>();
            foreach (var (current, _) in family)
            {
                current.Status = InstanceStatus.Cancelled;
                current.Completedat = now;
                closed.AddRange(current.WorkflowSteps.Where(r => r.Workflowstepactionid is null).Select(r => r.Id));
            }
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return EngineResult.Ok(instance) with { Closed = closed };
        }

        // A process's [Cancelled] code (SDK 1.17), when it has one, in the cancel's transaction: null when the cancel may go on
        // (no code, or Continue), else the cancel's answer - the code's refusal, its failure, or the code unavailable.
        private async Task<EngineResult?> CancelCodeAsync(WorkflowInstance current, bool withParent, Guid actorId, DateTime now,
            Func<Task<OrganizationView>> organizationOf)
        {
            var design = (await versions.OfInstanceAsync(current.Templateworkflowid, current.Templateworkflowversionid))?.Template;
            if (design is null)
                return null;
            var check = catalog.Check(design);
            if (check.Code is not { Cancelled: { } method } code)
                return null; // no code runs: cancelled as before
            if (!check.Available)
                return Unavailable(design, check);
            var organization = await organizationOf();
            var actor = organization.FindPerson(actorId) ?? new PersonInfo(actorId, string.Empty, string.Empty, null, null, null, null);
            var initiator = organization.FindPerson(current.Initiatoruserid) ?? actor;
            var context = new FlowContext(current.Id, design.Id, Guid.Empty, null, initiator, actor, now, organization,
                dataStore.For(code, canWrite: true), tables, taskPeople, CancellationToken.None);
            var request = Activator.CreateInstance(typeof(CancelRequest<>).MakeGenericType(code.FormType!),
                FormValues.Parse(current.Formdata).ToForm(code), context, withParent)!;
            var (answer, failure) = ProcessCodeGuard.Invoke(code, method, request, current.Id, logger);
            var refusal = failure ?? answer switch
            {
                ActionResult { IsRejected: true } rejected => string.IsNullOrWhiteSpace(rejected.Message) ? Text.Of("engine.codeRefusedCancel") : rejected.Message,
                ActionResult => null,
                _ => Text.Of("processes.codeGaveNoAnswer", new { method = $"{code.ClassName}.{method.Name}" })
            };
            if (refusal is null)
                return null;
            return EngineResult.Fail(withParent ? Text.Of("engine.subProcessNotCancelled", new { number = current.Requestnumber, refusal }) : refusal);
        }

        private async Task<OrganizationView> OrganizationAsync() =>
            new(await userRepository.GetAllAsync(), await positionRepository.GetAllAsync(), await departmentRepository.GetAllAsync());

        // ---- Shared ----------------------------------------------------------------------------

        // One call on a running process at a time (its lock, held until the call's transaction ends): what a call decides
        // on - the process's rows, its form, its status - is read after it, so two calls never both work from the state
        // before the other (the last tasks of two parallel branches, an action and a cancel).
        private Task LockAsync(Guid instanceId) => locks.TakeAsync($"instance:{instanceId:N}");

        // The task rows a call opened (the one open-task definition), for the news told after it (TaskNews).
        private static List<Guid> OpenedBy(Run run, TemplateWorkflow design) =>
            run.NewRows.Where(r => WorkflowStepTypes.IsOpenTask(r, design.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == r.Templateworkflowstepid)?.Steptype))
                .Select(r => r.Id).ToList();

        // describe: who acts, as process code sees them (a person, or the timer).
        private async Task<Run> NewRunAsync(TemplateWorkflow design, CompiledProcess? code, WorkflowInstance instance, FormValues form,
            Func<OrganizationView, PersonInfo> describe, DateTime now)
        {
            var organization = new OrganizationView(
                await userRepository.GetAllAsync(),
                await positionRepository.GetAllAsync(),
                await departmentRepository.GetAllAsync());
            var acting = describe(organization);
            var initiator = organization.FindPerson(instance.Initiatoruserid) ?? acting;
            // One per call, the same object in every process code call of it (its [Action]s, [StepExit], paths, [StepEnter]): a
            // record file keeps the row a press opened by it (DataCode.Record), so it must never serve two calls.
            var data = code is null ? null : dataStore.For(code, canWrite: true);
            return new Run(design, code, instance, form, Fields(design), organization, initiator, acting, now, data, tables, taskPeople, logger);
        }

        private EngineResult Unavailable(TemplateWorkflow design, ProcessCheck check)
        {
            logger.LogError("Process {Template} ({Name}) is unavailable: {Problems}", design.Id, design.Name, string.Join(" | ", check.Problems));
            return EngineResult.Fail(Text.Of("engine.unavailable", new { name = design.Name, problem = check.Problems.FirstOrDefault() }), HttpStatusCode.Conflict);
        }

        private static Dictionary<Guid, TemplateWorkflowField> Fields(TemplateWorkflow design) =>
            design.TemplateWorkflowFields.ToDictionary(f => f.Id);

        private static string? Trim(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        /// <summary>A failure that must undo the whole call; its message is for the user.</summary>
        private sealed class EngineFailure(string message) : Exception(message);

        /// <summary>
        /// A sub-process to start: the task row that starts it, which process (the design's "this step starts that
        /// process"), and its start form as the process code gave it (null: an empty form).
        /// </summary>
        private sealed record SubStart(WorkflowStep Row, TemplateWorkflowRelation Relation, object? Form);

        /// <summary>How many more sub-processes one engine call may start, theirs included: a process that starts itself without end is stopped.</summary>
        private sealed class StartBudget
        {
            public int Left = 200; // as Run.MaxRowsPerCall: a design that loops without waiting
        }

        /// <summary>
        /// One engine call over loaded data: opens rows, follows every path that holds, calls process
        /// code behind a guard. Nothing here touches the database; the caller saves (in its transaction).
        /// </summary>
        private sealed class Run(
            TemplateWorkflow design,
            CompiledProcess? code,
            WorkflowInstance instance,
            FormValues form,
            IReadOnlyDictionary<Guid, TemplateWorkflowField> fields,
            OrganizationView organization,
            PersonInfo initiator,
            PersonInfo actor,
            DateTime now,
            IProcessData? data,
            IProductTables tables,
            ITaskPeople taskPeople,
            ILogger logger)
        {
            private const int MaxRowsPerCall = 200;           // a design that loops without waiting

            private readonly Dictionary<Guid, TemplateWorkflowStep> steps = design.TemplateWorkflowSteps.ToDictionary(s => s.Id);
            private readonly List<TemplateWorkflowTransition> transitions =
                design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowTransitionFromSteps).ToList();
            private int opened;

            /// <summary>The rows this call opened (to be added explicitly when saving).</summary>
            public List<WorkflowStep> NewRows { get; } = new();

            /// <summary>The sub-processes those rows start; the caller starts them once the rows are saved.</summary>
            public List<SubStart> Starts { get; } = new();

            /// <summary>
            /// Adds a row for the step. A Task waits, and so does the start reached by a path (the initiator's task); a path
            /// may lead back to the step it leaves (2026-12-01): the new row is that step's next visit (IsRevisit).
            /// </summary>
            public WorkflowStep Open(TemplateWorkflowStep step, Guid? transitionId)
            {
                if (++opened > MaxRowsPerCall)
                    throw new EngineFailure(Text.Of("engine.loopsWithoutWaiting"));

                var row = new WorkflowStep
                {
                    Id = Guid.NewGuid(),
                    Workflowinstanceid = instance.Id,
                    Templateworkflowstepid = step.Id,
                    Templateworkflowtransitionid = transitionId,
                    Createdat = now
                };
                instance.WorkflowSteps.Add(row);
                NewRows.Add(row);

                if (WorkflowStepTypes.IsTask(step.Steptype, transitionId))
                {
                    Enter(row);
                    if (WorkflowStepTypes.Waits(step.Steptype))
                        NoteSubProcesses(row, step);
                }
                return row;
            }

            /// <summary>
            /// Arriving at a task row whose step starts sub-processes (TemplateWorkflowRelations): what to start is
            /// noted for the caller. The process code gives a relation's start forms ([SubProcess], SDK 1.15) - one
            /// sub-process each, none for none; without code, one with an empty form.
            /// </summary>
            private void NoteSubProcesses(WorkflowStep row, TemplateWorkflowStep step)
            {
                foreach (var relation in step.TemplateWorkflowRelations.OrderBy(r => r.Id))
                {
                    if (code is null || !code.SubProcesses.TryGetValue(relation.Id, out var method))
                    {
                        Starts.Add(new SubStart(row, relation, null));
                        continue;
                    }
                    var revisit = WorkflowStepTypes.IsRevisit(instance.WorkflowSteps, row);
                    var answer = Call<System.Collections.IEnumerable>(method, typeof(SubProcessRequest<>), ctx => [form.ToForm(code), ctx, revisit], row, relation.Id);
                    List<object?> forms;
                    try
                    {
                        forms = answer.Cast<object?>().ToList(); // a lazy sequence runs the process code here
                    }
                    catch (Exception exception)
                    {
                        logger.LogError(exception, "Process code {Class}.{Method} failed giving its start forms (process {Template}, relation {Relation})",
                            code.ClassName, method.Name, code.TemplateId, relation.Id);
                        throw new EngineFailure(Text.Of("processes.codeFailed", new { method = $"{code.ClassName}.{method.Name}" }));
                    }
                    foreach (var given in forms)
                        Starts.Add(new SubStart(row, relation, given
                            ?? throw new EngineFailure(Text.Of("engine.emptyStartForm", new { method = $"{code.ClassName}.{method.Name}" }))));
                }
            }

            /// <summary>
            /// Every path out of the row's step for this action (null: automatic paths) whose condition
            /// holds opens its target; a path without a condition always holds. An action without
            /// paths, or whose paths' conditions all fail, ends its branch there (2026-12-01: it used to
            /// refuse the call); with no open task left the process is Completed (Finish). Branches never
            /// merge: two paths to the same step open two tasks.
            /// </summary>
            public void Advance(WorkflowStep row, Guid? actionId)
            {
                var holding = transitions
                    .Where(t => t.Fromstepid == row.Templateworkflowstepid && t.Templateworkflowstepactionid == actionId)
                    .Where(t => Holds(t, row, actionId))
                    .ToList();
                foreach (var transition in holding)
                    Open(steps[transition.Tostepid], transition.Id);
            }

            /// <summary>Runs the action's handler in process code, if it has one; it may refuse or set fields.</summary>
            /// <summary>
            /// Leaving a row: the action's handlers (SDK 1.8: several, in order; the first refusal stops
            /// them all), then the step's exit code (SDK 1.10, whatever the action); both on the same form.
            /// </summary>
            public void Leave(WorkflowStep row, TemplateWorkflowStepAction? action)
            {
                if (code is null)
                    return;
                var handlers = action is not null && code.Actions.TryGetValue(action.Id, out var methods) ? methods : [];
                var exit = code.StepExits.GetValueOrDefault(row.Templateworkflowstepid);
                if (handlers.Count == 0 && exit is null)
                    return;

                var formObject = form.ToForm(code);
                foreach (var method in handlers)
                {
                    // ActionRequest.Comment stays in the SDK (it only grows) and is always null.
                    var result = Call<ActionResult>(method, typeof(ActionRequest<>), ctx => [formObject, ctx, null], row, action!.Id);
                    if (result.IsRejected)
                        throw new EngineFailure(string.IsNullOrWhiteSpace(result.Message) ? Text.Of("engine.actionRefused") : result.Message);
                }
                if (exit is not null)
                {
                    // The form as the actions left it, before the Post-work: a grid row without an Id (added by an action's code,
                    // or stored before its grid had one) gets it now, on the row object too - the Post-work writes a table row
                    // by it (FormValues, rule 2).
                    form.FromForm(code, formObject, fields);
                    RunStepCode(exit, row, action?.Id, formObject);
                }
                form.FromForm(code, formObject, fields);
            }

            /// <summary>Arriving at a task row: the step's enter code (SDK 1.10), if it has one.</summary>
            private void Enter(WorkflowStep row)
            {
                if (code is null || code.StepEnters.GetValueOrDefault(row.Templateworkflowstepid) is not { } enter)
                    return;
                var formObject = form.ToForm(code);
                RunStepCode(enter, row, null, formObject);
                form.FromForm(code, formObject, fields);
            }

            private void RunStepCode(MethodInfo method, WorkflowStep row, Guid? actionId, object formObject)
            {
                var revisit = WorkflowStepTypes.IsRevisit(instance.WorkflowSteps, row);
                var result = Call<StepResult>(method, typeof(StepRequest<>), ctx => [formObject, ctx, revisit], row, actionId);
                if (result.IsRejected)
                    throw new EngineFailure(string.IsNullOrWhiteSpace(result.Message) ? Text.Of("engine.stepRefused") : result.Message);
            }

            /// <summary>
            /// Runs last, after the action is recorded and the next steps are opened: one open task
            /// anywhere in the process (any branch) keeps it Running; none left makes it Completed.
            /// </summary>
            public void Finish()
            {
                if (instance.WorkflowSteps.Any(r => WorkflowStepTypes.IsOpenTask(r, steps.GetValueOrDefault(r.Templateworkflowstepid)?.Steptype)))
                    return;

                instance.Status = InstanceStatus.Completed;
                instance.Completedat = now;
            }

            private bool Holds(TemplateWorkflowTransition transition, WorkflowStep row, Guid? actionId)
            {
                if (code is null || !code.Transitions.TryGetValue(transition.Id, out var method))
                    return true;
                var formObject = form.ToForm(code);
                return Call<bool>(method, typeof(TransitionRequest<>), ctx => [formObject, ctx], row, actionId);
            }

            // Every call into process code goes through the shared guard (ProcessCodeGuard); any
            // failure undoes the whole engine call.
            private T Call<T>(MethodInfo method, Type requestType, Func<IFlowContext, object?[]> arguments, WorkflowStep row, Guid? elementId)
            {
                var context = new FlowContext(instance.Id, design.Id, row.Templateworkflowstepid, elementId,
                    initiator, actor, now, organization, data!, tables, taskPeople, CancellationToken.None,
                    Arrival.Of(row, instance.WorkflowSteps, design)?.ToSdk(organization), row.Id);
                var request = Activator.CreateInstance(requestType.MakeGenericType(code!.FormType!), arguments(context))!;
                var (answer, failure) = ProcessCodeGuard.Invoke(code, method, request, elementId, logger);
                if (failure is not null)
                    throw new EngineFailure(failure);
                if (answer is not T typed)
                    throw new EngineFailure(Text.Of("processes.codeGaveNoAnswer", new { method = $"{code.ClassName}.{method.Name}" }));
                return typed;
            }
        }
    }
}
