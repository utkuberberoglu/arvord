using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// The code of the "Leave Request" process; the other files in this folder add to this class. A person asks for leave
    /// (Start), their manager accepts or rejects it (Request Check), and the outcome comes back to the person (Result).
    /// Its design: db/sample-leave-request.sql.
    /// </summary>
    [Process("9964db49-0027-4ba9-a231-20d75bf9690b")]
    public sealed partial class LeaveRequestProcess : ProcessDefinition<LeaveRequestFormData>
    {
        // The Id the rules compare with (TemplateWorkflowStepActions.Id): "Request Check" -> "Reject".
        public static readonly Guid RejectActionId = Guid.Parse("04c50948-3a7d-416d-a8c8-288dc19dfe17");
    }
}
