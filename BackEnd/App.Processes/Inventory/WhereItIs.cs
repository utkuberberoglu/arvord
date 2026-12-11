using System.Globalization;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The package's state words, each with its tone - one set for the whole package (DESIGN.md "The states"), so a state is
    /// said the same way on every page and in every list. A list cell takes one as a <see cref="CellState"/> (<see cref="Cell"/>);
    /// where an order is takes it with the step it waits on (<see cref="ProcessPlace.Cell"/>). The tone is the meaning, never a
    /// colour: Draft sky (a quote), Waiting amber (a person must decide), Open and Part blue (under way), Done green, Stopped
    /// slate, Warning amber ("Short" is always amber, never red).
    /// </summary>
    public sealed record TradeState(string Text, StateTone Tone)
    {
        /// <summary>The state's word without what it adds ("Quote" of "Quote, valid until 10 Dec 2026"): what a step of that name is not said beside.</summary>
        public string Word { get; init; } = Text;

        // Draft: prices asked or given, nothing ordered yet.
        public static readonly TradeState Quote = new("Quote", StateTone.Draft);

        // Waiting: a person must decide before it goes on.
        public static readonly TradeState WaitingForApproval = new("Waiting for approval", StateTone.Waiting);
        public static readonly TradeState SentBack = new("Sent back", StateTone.Waiting);
        public static readonly TradeState SentBackForRecount = new("Sent back for recount", StateTone.Waiting);

        // Open: under way, nothing of it done.
        public static readonly TradeState Ordered = new("Ordered", StateTone.Open);
        public static readonly TradeState InProduction = new("In production", StateTone.Open);
        public static readonly TradeState Running = new("Running", StateTone.Open);
        public static readonly TradeState OnOrder = new("On order", StateTone.Open);

        // Part: under way, some of it done.
        public static readonly TradeState ReceivedInPart = new("Received in part", StateTone.Part);
        public static readonly TradeState DeliveredInPart = new("Delivered in part", StateTone.Part);
        public static readonly TradeState MadeInPart = new("Made in part", StateTone.Part);
        public static readonly TradeState InPart = new("In part", StateTone.Part);

        // Done: finished as wanted.
        public static readonly TradeState Received = new("Received", StateTone.Done);
        public static readonly TradeState Delivered = new("Delivered", StateTone.Done);
        public static readonly TradeState Made = new("Made", StateTone.Done);
        public static readonly TradeState Closed = new("Closed", StateTone.Done);
        public static readonly TradeState Approved = new("Approved", StateTone.Done);
        public static readonly TradeState Default = new("Default", StateTone.Done);

        // Stopped: ended without effect. Quote closed: a quote ended by its Close quote - no order came of it (Rejected is the
        // approver's Reject of an order).
        public static readonly TradeState Rejected = new("Rejected", StateTone.Stopped);
        public static readonly TradeState QuoteClosed = new("Quote closed", StateTone.Stopped);
        public static readonly TradeState Cancelled = new("Cancelled", StateTone.Stopped);
        public static readonly TradeState Expired = new("Expired", StateTone.Stopped);
        public static readonly TradeState RemovedFromUse = new("Removed from use", StateTone.Stopped);
        public static readonly TradeState Left = new("Left", StateTone.Stopped);

        // Warning: look at it - something is missing or about to be.
        public static readonly TradeState Low = new("Low", StateTone.Warning);
        public static readonly TradeState Differs = new("Differs", StateTone.Warning);

        /// <summary>A quote with its last day: "Quote, valid until 10 Dec 2026".</summary>
        public static TradeState QuoteUntil(DateTime validUntil) => new($"Quote, valid until {Day(validUntil)}", StateTone.Draft) { Word = Quote.Text };

        /// <summary>How many are missing, in the item's unit: "Short 2", "Short 0.350".</summary>
        public static TradeState Short(decimal missing, UnitOfMeasure unit) => new("Short " + ItemLines.Text(missing, unit), StateTone.Warning);

        /// <summary>A price or a quote about to end: "Ends today", "Ends in 1 day", "Ends in 4 days".</summary>
        public static TradeState EndsIn(int days) =>
            new(days <= 0 ? "Ends today" : days == 1 ? "Ends in 1 day" : $"Ends in {days} days", StateTone.Warning);

        /// <summary>A day as the package writes it: "10 Dec 2026".</summary>
        public static string Day(DateTime day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        /// <summary>The state in a list cell, with an optional second line under it.</summary>
        public CellState Cell(string? detail = null) => new(Text, Tone, detail);
    }

    /// <summary>
    /// Where one process is, as <see cref="WhereItIs"/> read it: its number and status, the steps it waits on now with the
    /// people who can act on each (the product's answer, delegates included), and the last action taken in it (which step,
    /// which action - the area's code knows its own GUIDs: "sent back", "rejected" - and when).
    /// </summary>
    public sealed class ProcessPlace(Guid instanceId, long number, string status, IReadOnlyList<WaitingStep> waiting,
        Guid? lastStepId, Guid? lastActionId, DateTime? lastActedAt)
    {
        public Guid InstanceId { get; } = instanceId;
        /// <summary>Its Process No.</summary>
        public long Number { get; } = number;
        /// <summary>Running, Completed or Cancelled (<see cref="ProcessStatus"/>).</summary>
        public string Status { get; } = status;
        /// <summary>The steps it waits on now (none once it ended; two on two branches).</summary>
        public IReadOnlyList<WaitingStep> Waiting { get; } = waiting;
        /// <summary>The design step (TemplateWorkflowSteps.Id) of the last action taken; null before any.</summary>
        public Guid? LastStepId { get; } = lastStepId;
        /// <summary>The design action (TemplateWorkflowStepActions.Id) last taken; null before any.</summary>
        public Guid? LastActionId { get; } = lastActionId;
        public DateTime? LastActedAt { get; } = lastActedAt;

        public bool IsRunning => Status == ProcessStatus.Running;
        public bool IsCompleted => Status == ProcessStatus.Completed;
        public bool IsCancelled => Status == ProcessStatus.Cancelled;

        /// <summary>Whether it waits on this design step now.</summary>
        public bool IsWaitingAt(Guid stepId) => Waiting.Any(w => w.StepId == stepId);

        /// <summary>
        /// The second line under its state while it runs: each step it waits on and whom - "Approve · waits for Priya Nair",
        /// several people by name ("waits for Priya Nair, Daniel Moore"), two steps apart by "; "; a step nobody can act on
        /// says why (the product's sentence). Null once it ended.
        /// </summary>
        public string? Detail => DetailBeside(null);

        /// <summary>
        /// Its "Where it is" cell: the state the area's code chose, with <see cref="Detail"/> under it - a step named as the
        /// state's word is not named again ("Quote" over "waits for Hannah Ward", not "Quote · waits for Hannah Ward").
        /// </summary>
        public CellState Cell(TradeState state) => state.Cell(DetailBeside(state.Word));

        // The second line under a state of this word (null: any state): a step whose name is the word is left out of it.
        private string? DetailBeside(string? word) => Waiting.Count == 0 ? null : string.Join("; ", Waiting.Select(w => Describe(w, word)));

        private static string Describe(WaitingStep step, string? word)
        {
            var said = step.People.Count > 0
                ? $"waits for {string.Join(", ", step.People.Select(p => p.Name))}"
                : step.Problem ?? "nobody can act on it";
            return string.Equals(step.StepName.Trim(), word, StringComparison.OrdinalIgnoreCase) ? said : $"{step.StepName} · {said}";
        }
    }

    /// <summary>
    /// "Where it is" for a whole list of processes - the one place every report of the package reads it, so the words never
    /// differ: read once (<see cref="Read"/>, after the list's own rows are read), then each row's
    /// <see cref="ProcessPlace"/>. The state word is the area's choice from the place (its status, the step it waits on,
    /// its last action, and for an order its progress - <see cref="OrderProgress"/>), always one of <see cref="TradeState"/>;
    /// a cancelled process is <see cref="TradeState.Cancelled"/>.
    ///
    ///   var where = WhereItIs.Read(request.Context, rows.Select(r => r.Id));
    ///   var place = where[row.Id];
    ///   var state = place.IsCancelled ? TradeState.Cancelled
    ///       : place.IsWaitingAt(ApproveStepId) ? TradeState.WaitingForApproval : ...;
    ///   Where = place.Cell(state)   // { text, tone, detail } in the list
    /// </summary>
    public sealed class WhereItIs
    {
        private readonly Dictionary<Guid, ProcessPlace> places;

        private WhereItIs(Dictionary<Guid, ProcessPlace> places) => this.places = places;

        /// <summary>Where these processes are now (one read of each kind for all of them). Reads only.</summary>
        public static WhereItIs Read(IFlowContext context, IEnumerable<Guid> instanceIds)
        {
            var ids = instanceIds.Distinct().ToList();
            if (ids.Count == 0)
                return new WhereItIs(new Dictionary<Guid, ProcessPlace>());
            var instances = context.Query<WorkflowInstance>().Where(i => ids.Contains(i.Id))
                .Select(i => new { i.Id, i.RequestNumber, i.Status })
                .ToList();
            var waiting = context.WaitingSteps(ids).ToLookup(w => w.InstanceId);
            var last = (from s in context.Query<WorkflowStep>()
                        where ids.Contains(s.WorkflowInstanceId)
                        join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                        select new { s.WorkflowInstanceId, s.TemplateWorkflowStepId, a.TemplateWorkflowStepActionId, a.CreatedAt, StepAt = s.CreatedAt })
                .ToList()
                .GroupBy(x => x.WorkflowInstanceId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.StepAt).First());
            return new WhereItIs(instances.ToDictionary(i => i.Id, i =>
            {
                var acted = last.GetValueOrDefault(i.Id);
                return new ProcessPlace(i.Id, i.RequestNumber, i.Status, waiting[i.Id].ToList(),
                    acted?.TemplateWorkflowStepId, acted?.TemplateWorkflowStepActionId, acted?.CreatedAt);
            }));
        }

        /// <summary>A process's place; an Id that was not read (or is no process) throws.</summary>
        public ProcessPlace this[Guid instanceId] => places.TryGetValue(instanceId, out var place)
            ? place
            : throw new KeyNotFoundException($"Process {instanceId} was not read: give it to WhereItIs.Read.");

        /// <summary>A process's place, or null when it was not read.</summary>
        public ProcessPlace? Of(Guid instanceId) => places.GetValueOrDefault(instanceId);
    }
}
