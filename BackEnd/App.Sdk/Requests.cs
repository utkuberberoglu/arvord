namespace App.Sdk
{
    // Every extension point takes one request object and returns one result object. New
    // information is added as new properties; the signatures never change, so process code
    // written against an older 1.x keeps compiling and running.

    /// <summary>What a path condition gets. The form is read-only by contract: conditions only decide.</summary>
    public sealed class TransitionRequest<TForm>(TForm form, IFlowContext context) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
    }

    /// <summary>What an action handler gets. It may set fields on the form (computed values are saved).</summary>
    public sealed class ActionRequest<TForm>(TForm form, IFlowContext context, string? comment) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        [Obsolete("Steps have no comment since SDK 1.9 (2026-10-03); always null.")]
        public string? Comment { get; } = comment;
    }

    /// <summary>An action handler's (and a [Cancelled] method's) answer: go on, or refuse the action with a message for the user.</summary>
    public sealed class ActionResult
    {
        private ActionResult(bool rejected, string? message)
        {
            IsRejected = rejected;
            Message = message;
        }

        public bool IsRejected { get; }
        public string? Message { get; }

        public static ActionResult Continue() => new(false, null);

        /// <summary>Nothing is saved and the user sees the message (plain English, one sentence).</summary>
        public static ActionResult Reject(string message) => new(true, message);
    }

    /// <summary>
    /// What a step's enter or exit code gets (SDK 1.10). It may set fields on the form (they are saved).
    /// IsRevisit: the request has been on this step before (it came back).
    /// </summary>
    public sealed class StepRequest<TForm>(TForm form, IFlowContext context, bool isRevisit) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        public bool IsRevisit { get; } = isRevisit;
    }

    /// <summary>A step's enter or exit code's answer: go on, or refuse with a message for the user (nothing is saved).</summary>
    public sealed class StepResult
    {
        private StepResult(bool rejected, string? message)
        {
            IsRejected = rejected;
            Message = message;
        }

        public bool IsRejected { get; }
        public string? Message { get; }

        public static StepResult Continue() => new(false, null);

        /// <summary>Nothing is saved and the user sees the message (plain English, one sentence).</summary>
        public static StepResult Reject(string message) => new(true, message);
    }

    /// <summary>
    /// What a [SubProcess] method gets (SDK 1.15): the form of the process that starts the sub-processes - read it to
    /// decide how many to start and with what; what is set on it here is not kept. IsRevisit: the request has been on
    /// this step before (it came back; the step starts its sub-processes again).
    /// </summary>
    public sealed class SubProcessRequest<TForm>(TForm form, IFlowContext context, bool isRevisit) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        public bool IsRevisit { get; } = isRevisit;
    }

    /// <summary>
    /// What a [Cancelled] method gets (SDK 1.17): the process's form as it was when it was cancelled - read it, what is set on
    /// it is not kept - and the context (Actor: the administrator who cancels; StepId, ActionId and RunStepId are empty).
    /// WithParent: it is cancelled because the process that started it as a sub-process was cancelled. Its answer is an
    /// ActionResult: Continue, or Reject(message) to stop the cancel.
    /// </summary>
    public sealed class CancelRequest<TForm>(TForm form, IFlowContext context, bool withParent) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        public bool WithParent { get; } = withParent;
    }

    /// <summary>
    /// The base class of every process. It has no abstract members, so members added to it later
    /// never break existing processes. Put [Transition] and [Action] methods in the derived class.
    /// </summary>
    public abstract class ProcessDefinition<TForm> where TForm : class, new()
    {
    }
}
