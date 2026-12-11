namespace App.Application.Features.Dashboard.Dto
{
    /// <summary>
    /// Everything the home screen needs for one user, computed server-side in a single call.
    /// Counts, overdue flags and assignee resolution are decided here, never in the frontend.
    /// </summary>
    public record DashboardDto
    {
        public int PendingCount { get; set; }
        public int RunningCount { get; set; }
        public int CompletedThisMonthCount { get; set; }
        public List<PendingStepDto> PendingSteps { get; set; } = new();
        /// <summary>
        /// Steps this user watches, while they wait ("You can watch"; user decision 2026-10-07): who they wait on and
        /// since when. Not their work - none they can act on (those are PendingSteps), and not counted.
        /// </summary>
        public List<WatchedStepDto> Watching { get; set; } = new();
        public List<MyInstanceDto> MyInstances { get; set; } = new();
        /// <summary>Delegations running now that involve this user: someone acts for them, or they act for someone.</summary>
        public List<DashboardDelegationDto> Delegations { get; set; } = new();
        /// <summary>Unfinished tickets given to this user ("My tickets"): the first ones, the due soonest first.</summary>
        public List<MyTicketDto> MyTickets { get; set; } = new();
        /// <summary>How many unfinished tickets they have in all (MyTickets is the start of them).</summary>
        public int MyTicketCount { get; set; }
    }

    /// <summary>An unfinished ticket given to the user, as Home lists it.</summary>
    public record MyTicketDto
    {
        /// <summary>ERP-12 (the ticket page's address).</summary>
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        /// <summary>Epic, Standard or SubTask.</summary>
        public string Kind { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        /// <summary>ToDo or InProgress.</summary>
        public string Category { get; set; } = string.Empty;
        public string? Priority { get; set; }
        /// <summary>1 (the most important) ... 5; null: no priority.</summary>
        public int? PriorityLevel { get; set; }
        /// <summary>yyyy-MM-dd.</summary>
        public string? DueDate { get; set; }
    }

    /// <summary>"Ali Yilmaz acts for you until …" (ActsForMe) or "You act for Ayse Kaya until …".</summary>
    public record DashboardDelegationDto
    {
        public bool ActsForMe { get; set; }
        /// <summary>The other side: the delegates' list (ActsForMe), or whose tasks.</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>When it ends (UTC, exclusive).</summary>
        public DateTime Until { get; set; }
    }

    /// <summary>A step waiting for this user (directly or through an active delegation).</summary>
    public record PendingStepDto
    {
        public Guid StepId { get; set; }
        public Guid InstanceId { get; set; }
        /// <summary>The request number people see and type (WorkflowInstances.RequestNumber).</summary>
        public long RequestNumber { get; set; }
        public string WorkflowName { get; set; } = string.Empty;
        public string StepName { get; set; } = string.Empty;
        public Guid InitiatorId { get; set; }
        public string InitiatorName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        /// <summary>When the step's timer takes its action by itself (null: no timer, or it already tried).</summary>
        public DateTime? TimerAt { get; set; }
        /// <summary>The action the timer takes ("Approve").</summary>
        public string? TimerAction { get; set; }
        /// <summary>The timer tried and could not (why); the step waits for a person.</summary>
        public string? TimerProblem { get; set; }
    }

    /// <summary>A waiting step this user watches: who it waits on, or why nobody can act.</summary>
    public record WatchedStepDto : PendingStepDto
    {
        /// <summary>The people who can act on it now ("Ali Yilmaz", "Ali Yilmaz (for Ayse Kaya)").</summary>
        public List<string> WaitingOn { get; set; } = new();
        /// <summary>Why nobody can act (null: someone can).</summary>
        public string? Problem { get; set; }
    }

    /// <summary>An instance this user started.</summary>
    public record MyInstanceDto
    {
        public Guid InstanceId { get; set; }
        /// <summary>The request number people see and type (WorkflowInstances.RequestNumber).</summary>
        public long RequestNumber { get; set; }
        public string WorkflowName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? CurrentStepName { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }
}
