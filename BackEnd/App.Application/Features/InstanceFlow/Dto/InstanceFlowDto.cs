using App.Application.Texts;
using App.Application.Features.Assignments;
using App.Domain.Entities;

namespace App.Application.Features.InstanceFlow.Dto
{
    /// <summary>
    /// Read-only picture of one running instance laid over its template: every template step
    /// becomes a node carrying its runtime state, every transition an edge flagged as traversed
    /// or not. Computed server-side in one call; the frontend only draws it.
    /// </summary>
    public record InstanceFlowDto
    {
        public Guid InstanceId { get; set; }
        /// <summary>The process it is a run of (the menu marks that process on the flow page).</summary>
        public Guid TemplateId { get; set; }
        /// <summary>The request number people see and type (WorkflowInstances.RequestNumber).</summary>
        public long RequestNumber { get; set; }
        /// <summary>The version the request runs on ("v2"; null: started before versions).</summary>
        public string? Version { get; set; }
        public string WorkflowName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public Guid InitiatorId { get; set; }
        public string InitiatorName { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string? CurrentStepName { get; set; }
        public List<FlowNodeDto> Nodes { get; set; } = new();
        public List<FlowEdgeDto> Edges { get; set; } = new();
        /// <summary>
        /// What happened, in order (a phone shows it as a timeline): every start and task row, loops and parallel branches
        /// included - the drawing (Nodes) shows one card per step, this one line per time the process was there.
        /// </summary>
        public List<FlowHistoryDto> History { get; set; } = new();
        /// <summary>The processes above it (it is their sub-process) and the sub-processes its steps started.</summary>
        public ProcessFamilyDto Family { get; set; } = new();
        /// <summary>The ticket it was started from, for someone who can see that ticket's project; null otherwise.</summary>
        public FlowTicketDto? Ticket { get; set; }
    }

    /// <summary>A ticket a process was started from: its key (ERP-12, the ticket page's address) and title.</summary>
    public record FlowTicketDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    /// <summary>Node states: NotReached, Pending, Completed.</summary>
    public record FlowNodeDto
    {
        public Guid TemplateStepId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string StepType { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        /// <summary>Who the step is assigned to (Task): one entry per target, in order.</summary>
        public List<FlowAssigneeDto> Assignees { get; set; } = new();
        /// <summary>Who watches the step (Task): they follow it, they cannot act; one entry per target.</summary>
        public List<FlowAssigneeDto> Watchers { get; set; } = new();
        /// <summary>The designer, the start step: its scheduled starts (they start the process by themselves).</summary>
        public List<FlowScheduleDto> Schedules { get; set; } = new();
        /// <summary>The designer, a task step: the processes it starts as sub-processes (it takes no action until they have finished).</summary>
        public List<FlowSubProcessDto> SubProcesses { get; set; } = new();
        public string State { get; set; } = string.Empty;
        public Guid? StepId { get; set; }
        public DateTime? OpenedAt { get; set; }
        /// <summary>When the step's timer takes its action by itself (null: no timer, or it already tried).</summary>
        public DateTime? TimerAt { get; set; }
        /// <summary>The action the timer takes ("Approve").</summary>
        public string? TimerAction { get; set; }
        /// <summary>The timer tried and could not (why); the step waits for a person.</summary>
        public string? TimerProblem { get; set; }
        public string? ActionName { get; set; }
        /// <summary>Who acted (a person's id is their user id; the Timer's has no picture).</summary>
        public Guid? ActedById { get; set; }
        public string? ActedByName { get; set; }
        public DateTime? ActedAt { get; set; }

        /// <summary>
        /// For a step not done yet: who can act on it now (the assignment rule resolved against today's
        /// organization, delegates included). Empty for Start / End and for completed steps.
        /// </summary>
        public List<FlowApproverDto> Approvers { get; set; } = new();

        /// <summary>Why nobody can act on the step (shown to the user), or null.</summary>
        public string? ApproverProblem { get; set; }

        /// <summary>The step has enter / exit code that runs (SDK 1.10): the flow marks it.</summary>
        public bool HasEnterCode { get; set; }
        public bool HasExitCode { get; set; }
        /// <summary>Designer, development machine: the step's enter / exit code file, running or not (Has... says which).</summary>
        public string? EnterCodeFile { get; set; }
        public string? ExitCodeFile { get; set; }

        /// <summary>The step is open and the person looking at the flow can act on it (the page links to its task).</summary>
        public bool CanAct { get; set; }

        /// <summary>
        /// The step's actions in order: the designer draws a port for each, with or without a path; the phone's flow shows
        /// them all on the step, the one taken (ActionName) apart.
        /// </summary>
        public List<FlowActionDto> Actions { get; set; } = new();

        // ---- Filled by the designer (the flow view leaves them empty) ----

        /// <summary>The step's timer: after this many minutes of waiting, TimerActionId is taken by itself.</summary>
        public int? TimerMinutes { get; set; }
        public Guid? TimerActionId { get; set; }
        /// <summary>What the timer counts (with a timer): Clock, or WorkingTime - the business calendar's working time.</summary>
        public string? TimerCounts { get; set; }
        /// <summary>Designer: the action the step takes by itself once its sub-processes have all finished (null: a person acts).</summary>
        public Guid? SubProcessesDoneActionId { get; set; }
        /// <summary>Flow page: the sub-processes this step started in this process, and how many of them have finished.</summary>
        public int SubProcessesStarted { get; set; }
        public int SubProcessesFinished { get; set; }
    }

    /// <summary>
    /// One assignment target: Type (User, Position, Department, DepartmentManager, Initiator,
    /// InitiatorManager) with the Id it needs, and the Label it is shown with. Detail tells apart
    /// targets with the same name (designer choices only).
    /// </summary>
    public record FlowAssigneeDto
    {
        public string Type { get; set; } = string.Empty;
        public Guid? UserId { get; set; }
        public Guid? PositionId { get; set; }
        public Guid? DepartmentId { get; set; }
        /// <summary>Denied: its people cannot act, even when another row names them (the start step: may not start).</summary>
        public bool IsExcluded { get; set; }
        /// <summary>The target as one phrase ("Position: Accountant"; "except …" when denied).</summary>
        public string Label { get; set; } = string.Empty;
        /// <summary>Its own name ("Accountant"), shown next to a type badge.</summary>
        public string Name { get; set; } = string.Empty;
        public string? Detail { get; set; }
    }

    public static class FlowAssigneeMapping
    {
        /// <summary>A step's target as the flow view and the designer show it.</summary>
        public static FlowAssigneeDto Target(this Assignees assignees, Assignee target) => new()
        {
            Type = target.Assigneetype,
            UserId = target.Userid,
            PositionId = target.Positionid,
            DepartmentId = target.Departmentid,
            IsExcluded = target.Isexcluded,
            Label = assignees.LabelOf(target),
            Name = assignees.NameOf(target.Assigneetype, target.Userid, target.Positionid, target.Departmentid)
        };

        /// <summary>
        /// What a list can take, for a picker, of the given types only (the active records): the requester-based targets
        /// first, then positions, people, departments and their managers. Labels come from the one place that names targets.
        /// </summary>
        public static List<FlowAssigneeDto> Choices(this Assignees assignees, List<User> users, List<Position> positions,
            List<Department> departments, IReadOnlyCollection<string> types)
        {
            var departmentNames = departments.ToDictionary(d => d.Id, d => d.Name);
            FlowAssigneeDto Target(string type, Guid? user = null, Guid? position = null, Guid? department = null, string? detail = null) => new()
            {
                Type = type,
                UserId = user,
                PositionId = position,
                DepartmentId = department,
                Label = assignees.LabelOf(type, user, position, department),
                Name = assignees.NameOf(type, user, position, department),
                Detail = detail
            };
            List<FlowAssigneeDto> all =
            [
                Target("Everyone"),
                Target("Initiator"),
                Target("InitiatorManager"),
                .. positions.Where(p => !p.Isdeleted).OrderBy(p => p.Name).Select(p => Target("Position", position: p.Id,
                    detail: p.Departmentid is Guid d ? departmentNames.GetValueOrDefault(d) : null)),
                .. users.Where(u => !u.Isdeleted).OrderBy(u => u.Firstname).ThenBy(u => u.Lastname).Select(u => Target("User", user: u.Id, detail: u.Email)),
                .. departments.Where(d => !d.Isdeleted).OrderBy(d => d.Name).Select(d => Target("Department", department: d.Id)),
                // A department with its sub-departments: offered only where it has some.
                .. departments.Where(d => !d.Isdeleted && departments.Any(c => !c.Isdeleted && c.Parentdepartmentid == d.Id)).OrderBy(d => d.Name)
                    .Select(d => Target("DepartmentTree", department: d.Id, detail: Text.Of("instanceFlow.andSubDepartments"))),
                .. departments.Where(d => !d.Isdeleted).OrderBy(d => d.Name).Select(d => Target("DepartmentManager", department: d.Id)),
            ];
            return all.Where(c => types.Contains(c.Type)).ToList();
        }
    }

    /// <summary>"This step starts that process", as the designer shows it on a task step (user decision 2026-10-12).</summary>
    public record FlowSubProcessDto
    {
        /// <summary>The row's Id (TemplateWorkflowRelations.Id): its process code is tied to it ([SubProcess]).</summary>
        public Guid Id { get; set; }
        public Guid ProcessId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Why it cannot start today (it takes no new processes, it was deleted), or null.</summary>
        public string? Problem { get; set; }
        /// <summary>Its [SubProcess] code runs: it says how many start and with what. Without it one starts, with an empty form.</summary>
        public bool HasCode { get; set; }
        /// <summary>Development machine: that code's file, running or not (HasCode says which).</summary>
        public string? CodeFile { get; set; }
        /// <summary>The start action it is started with (2026-11-15; null: its start's one action) and the ones to choose from.</summary>
        public Guid? StartActionId { get; set; }
        public List<FlowActionDto> StartActions { get; set; } = new();
    }

    /// <summary>
    /// A scheduled start as the designer shows it: how often from its first run, on whose behalf, which start action;
    /// when it last ran and runs next (derived); Problem: why it could not start (it waits until tried again).
    /// </summary>
    public record FlowScheduleDto
    {
        public Guid Id { get; set; }
        /// <summary>Once, Daily, Weekly or Monthly.</summary>
        public string Repeat { get; set; } = string.Empty;
        public DateTime StartsAt { get; set; }
        /// <summary>A run on a day that is not a working day: Run (anyway), NextWorkday or Skip.</summary>
        public string OnNonWorkingDay { get; set; } = string.Empty;
        public DateTime? NextRunAt { get; set; }
        public DateTime? LastRunAt { get; set; }
        public Guid OnBehalfOfUserId { get; set; }
        public string OnBehalfOfName { get; set; } = string.Empty;
        public Guid ActionId { get; set; }
        public string ActionName { get; set; } = string.Empty;
        public string? Problem { get; set; }
    }

    public record FlowActionDto
    {
        public Guid ActionId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Not offered the first time the step is reached.</summary>
        public bool HideOnFirstVisit { get; set; }
        /// <summary>Not offered when the step is reached again.</summary>
        public bool HideOnRevisit { get; set; }
        /// <summary>The flow designer and the flow page (2026-12-02: the card's ⚡ counts it): the action has [Action] code that runs.</summary>
        public bool HasCode { get; set; }
        /// <summary>The flow designer only: the file binding the action ([Action]), when written; null elsewhere.</summary>
        public string? CodeFile { get; set; }
    }

    /// <summary>
    /// One time the process was at a step. State: Pending (waits for someone), Completed (acted on, or the start passed),
    /// Stopped (the process ended before anyone acted). CameFrom: the step and action whose path opened it (null: the
    /// first start). Who it waits for is the step's node (Approvers, ApproverProblem); WaitsFor: why a pending one takes no
    /// action yet (its sub-processes still run - SubProcessWait's words). ActorType: who took the action - User, Timer or
    /// Schedule (ActorType), so a screen tells a person from the Timer without reading the name.
    /// </summary>
    public record FlowHistoryDto
    {
        public Guid StepId { get; set; }
        public Guid TemplateStepId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string StepType { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public DateTime OpenedAt { get; set; }
        public string? CameFromStep { get; set; }
        public string? CameFromAction { get; set; }
        public string? ActionName { get; set; }
        public Guid? ActedById { get; set; }
        public string? ActedByName { get; set; }
        public string? ActorType { get; set; }
        public DateTime? ActedAt { get; set; }
        public string? WaitsFor { get; set; }
    }

    public record FlowApproverDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? PositionName { get; set; }
        public string Email { get; set; } = string.Empty;
        /// <summary>Set when this person acts as a delegate for someone.</summary>
        public string? OnBehalfOf { get; set; }
        /// <summary>In the list the running step was delegated to, not one of the design's targets.</summary>
        public bool Delegated { get; set; }
    }

    public record FlowEdgeDto
    {
        public Guid TransitionId { get; set; }
        public Guid FromStepId { get; set; }
        public Guid ToStepId { get; set; }
        public string? ActionName { get; set; }
        public bool HasCondition { get; set; }
        /// <summary>The action the path leaves from (null: automatic path).</summary>
        public Guid? ActionId { get; set; }
        /// <summary>Designer, development machine: the path's condition file, built or not (HasCondition says which).</summary>
        public string? ConditionFile { get; set; }
        /// <summary>
        /// Designer, development machine: that file is still the skeleton the designer wrote and holds nothing else, so "Remove
        /// condition" deletes it; false with a file: the condition was changed by hand (removed in the editor).
        /// </summary>
        public bool CanRemoveCondition { get; set; }
        public bool Traversed { get; set; }
    }
}
