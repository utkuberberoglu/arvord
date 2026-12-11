using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>Runs on "Request Check" each time the request arrives at it (request.IsRevisit: it was here before).</summary>
        [StepEnter("f8c506e0-ae76-4d3a-baa5-1600c14445c4")] // the step's Id (TemplateWorkflowSteps.Id): "Request Check"; the method's name does not bind it
        public StepResult OnRequestCheckEnter(StepRequest<LeaveRequest2FormData> request)
        {
            // request.Form: the process fields (set them here; they are saved).
            // request.Context.ArrivedBy: the action that brought the request here (null on the first step).
            // Return StepResult.Reject("...") to refuse: nothing is saved and the user sees the message.
            return StepResult.Continue();
        }
    }
}
