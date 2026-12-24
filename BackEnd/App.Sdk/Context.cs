namespace App.Sdk
{
    // Read-only views that the core implements and process code only consumes. Process code never
    // implements these interfaces, so adding members to them is not a breaking change.

    /// <summary>Where the process is and who is acting.</summary>
    public interface IFlowContext
    {
        Guid InstanceId { get; }
        Guid TemplateId { get; }

        /// <summary>The step being acted on or left (template step Id).</summary>
        Guid StepId { get; }

        /// <summary>The action taken; null for automatic paths (from a Start without actions).</summary>
        Guid? ActionId { get; }

        /// <summary>
        /// The running step's row (SDK 1.14; Tables.WorkflowStep.Id): who acted on it, when and in which request
        /// are read from it, so data written by an action can point to it ([References(typeof(Tables.WorkflowStep))])
        /// instead of copying them. In action handlers and [StepExit] the row is already saved; a row opened in this
        /// call ([StepEnter]) is saved at its end. Guid.Empty for the page rules and commands (no step is acted on).
        /// </summary>
        Guid RunStepId { get; }

        PersonInfo Initiator { get; }

        /// <summary>
        /// The person acting; for automatic paths, the one whose action led here. When the step's timer takes the action
        /// (SDK 1.13), it is the timer: Name "Timer", no e-mail, position or department, and nobody in the organization.
        /// </summary>
        PersonInfo Actor { get; }

        /// <summary>
        /// The action that brought the request to this step (SDK 1.10): which step, which action, who,
        /// when - followed back through automatic paths. Null on the first step (nothing came before).
        /// </summary>
        ArrivedBy? ArrivedBy { get; }

        DateTime UtcNow { get; }

        IOrganizationView Organization { get; }

        /// <summary>The process's own data models (SDK 1.2): read and write its [DataModel] tables.</summary>
        IProcessData Data { get; }

        /// <summary>Signals that the core has stopped waiting; long work must stop.</summary>
        CancellationToken CancellationToken { get; }

        /// <summary>
        /// A product table as a read-only LINQ query (SDK 1.3); T is one of the App.Sdk.Tables classes.
        /// The query runs in SQL when it is enumerated (ToList, First, Count...).
        /// </summary>
        IQueryable<T> Query<T>() where T : class;

        /// <summary>
        /// A request's form values as that process's form class (SDK 1.3), e.g. an earlier request
        /// of the same person. Null when the request is not found or belongs to another process.
        /// </summary>
        TForm? FormOf<TForm>(Guid instanceId) where TForm : class;

        /// <summary>
        /// The steps these processes wait on now and who can act on each (SDK 1.17) - the product's own answer: the step's
        /// assignment as the organization is today, the people it was delegated to and everyone's delegates, as Home and
        /// Process monitor show it. Asked once for a whole list (a report's rows, read first with ToList - not while a query
        /// of yours is still being read), read only. Only running processes have any; a process waiting on two branches has
        /// two. As saved: what the current call changes is not in it yet.
        /// </summary>
        IReadOnlyList<WaitingStep> WaitingSteps(IEnumerable<Guid> instanceIds);
    }

    /// <summary>
    /// A step a process waits on (SDK 1.17): the process, the step's running row (Tables.WorkflowStep.Id) and its design
    /// step, its name, since when (UTC), who can act on it now and, when nobody can, why (a sentence for people).
    /// </summary>
    public sealed record WaitingStep(Guid InstanceId, Guid RunStepId, Guid StepId, string StepName, DateTime Since,
        IReadOnlyList<PersonInfo> People, string? Problem);

    /// <summary>The action that opened a step: on StepName, By chose ActionName at At (UTC).</summary>
    public sealed record ArrivedBy(Guid StepId, string StepName, Guid ActionId, string ActionName, PersonInfo? By, DateTime At);

    /// <summary>A person as the organization knows them today (deleted people are not returned).</summary>
    public sealed record PersonInfo(
        Guid Id,
        string Name,
        string Email,
        Guid? PositionId,
        string? PositionName,
        Guid? DepartmentId,
        string? DepartmentName);

    /// <summary>Questions about the organization; answers reflect it at the moment of asking.</summary>
    public interface IOrganizationView
    {
        PersonInfo? FindPerson(Guid personId);

        /// <summary>The people in the position the person's position reports to.</summary>
        IReadOnlyList<PersonInfo> ManagersOf(Guid personId);

        IReadOnlyList<PersonInfo> PeopleInPosition(Guid positionId);

        /// <summary>People whose position is in the department (not its sub-departments).</summary>
        IReadOnlyList<PersonInfo> PeopleInDepartment(Guid departmentId);
    }
}
