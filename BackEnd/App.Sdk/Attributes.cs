namespace App.Sdk
{
    // Process code is tied to the design by GUID, never by name: renaming a process, a step,
    // an action or a field in the designer does not break the code. GUIDs are never reused.

    /// <summary>Marks the class that holds one process's code; the GUID is the process template's Id.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ProcessAttribute(string templateId) : Attribute
    {
        public Guid TemplateId { get; } = Guid.Parse(templateId);
    }

    /// <summary>Ties a form property to a process field; the GUID is the field's Id.</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class FieldAttribute(string fieldId) : Attribute
    {
        public Guid FieldId { get; } = Guid.Parse(fieldId);
    }

    /// <summary>
    /// A grid row's Id (SDK 1.18), on one Guid property of a grid's row class: <c>[RowId] public Guid RowId { get; set; }</c>.
    /// The product keeps it with its row from step to step - through edits, reordering, other rows removed, the page drawn
    /// again and process code -, so a table row written from a grid row can be found again by it. A row the page adds gets a
    /// new one; an Id the page sends that this process's grid never had is replaced (the browser is not trusted); process code
    /// may set any, and a row it adds without one gets a new one. The page designer adds it when the grid is written to a
    /// table. A grid without it stores its rows as before.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class RowIdAttribute : Attribute;

    /// <summary>
    /// Marks the condition of one path (transition); the GUID is the transition's Id.
    /// Signature: <c>public bool Name(TransitionRequest&lt;TForm&gt; request)</c>.
    /// A path without such a method is unconditional. Every path that holds is followed.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class TransitionAttribute(string transitionId) : Attribute
    {
        public Guid TransitionId { get; } = Guid.Parse(transitionId);
    }

    /// <summary>
    /// Marks a handler of one step action (optional); the GUID is the action's Id. It runs before
    /// the action is saved. Signature: <c>public ActionResult Name(ActionRequest&lt;TForm&gt; request)</c>.
    /// An action may have several handlers (SDK 1.8; e.g. your own and the ones the page designer writes
    /// to save fields into a table): they run in method-name order, in the action's transaction; the
    /// first Reject stops the rest and nothing any of them wrote is kept.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class ActionAttribute(string actionId) : Attribute
    {
        public Guid ActionId { get; } = Guid.Parse(actionId);
    }

    /// <summary>
    /// Code that runs when the request arrives at a task step (SDK 1.10); the GUID is the step's Id. It runs
    /// each time the step's task opens (request.IsRevisit: it was here before), in the transaction of the
    /// action that led here. Signature: <c>public StepResult OnStepEnter(StepRequest&lt;TForm&gt; request)</c>.
    /// It may set fields on the form; Reject undoes the action that led here.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class StepEnterAttribute(string stepId) : Attribute
    {
        public Guid StepId { get; } = Guid.Parse(stepId);
    }

    /// <summary>
    /// Code that runs when the request leaves a step, whichever action was taken (SDK 1.10); the GUID is the
    /// step's Id. It runs after the action's own [Action] handlers and before the paths are decided, in the
    /// action's transaction. Signature: <c>public StepResult OnStepExit(StepRequest&lt;TForm&gt; request)</c>.
    /// It may set fields on the form; Reject refuses the action (nothing is saved).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class StepExitAttribute(string stepId) : Attribute
    {
        public Guid StepId { get; } = Guid.Parse(stepId);
    }

    /// <summary>
    /// The start forms of one sub-process a step starts (SDK 1.15); the GUID is the relation's Id
    /// (TemplateWorkflowRelations.Id: "this step starts that process"). It runs when the request arrives at the step,
    /// after its [StepEnter], in the transaction of the action that led there. One sub-process is started for each
    /// form it answers - none for none - on behalf of the person whose action led there, and the step takes no action
    /// until they have all finished. Signature:
    /// <c>public IEnumerable&lt;TChildForm&gt; Name(SubProcessRequest&lt;TForm&gt; request)</c>, TChildForm being the
    /// started process's form class. Without such a method one sub-process starts, with an empty form.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class SubProcessAttribute(string relationId) : Attribute
    {
        public Guid RelationId { get; } = Guid.Parse(relationId);
    }

    /// <summary>
    /// Code that runs when an administrator cancels a running process (SDK 1.17), at most one per process: undo what the
    /// running process holds (parts it reserved, a slot it booked). It runs for the process cancelled and for each of its
    /// running sub-processes cancelled with it (request.WithParent), the process first, all in the cancel's one transaction,
    /// before the cancel is saved. Continue lets the cancel go on; Reject - or a failure - stops it: nothing is cancelled,
    /// nothing any of them wrote is kept, and the administrator sees the message. Signature:
    /// <c>public ActionResult Name(CancelRequest&lt;TForm&gt; request)</c>. A process without one is cancelled as before.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class CancelledAttribute : Attribute;
}
