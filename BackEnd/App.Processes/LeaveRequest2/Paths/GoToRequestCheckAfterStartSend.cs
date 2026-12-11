using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>"Start" --Send--> "Request Check". Return true to follow this path.</summary>
        [Transition("8bcb5c7e-bd7e-4ee1-8658-d493e3109686")] // this path's Id (TemplateWorkflowTransitions.Id): "Start" --Send--> "Request Check"; the method's name does not bind it
        public bool GoToRequestCheckAfterStartSend(TransitionRequest<LeaveRequest2FormData> request)
        {
            // TODO: decide from request.Form (the process fields) and request.Context
            // (who started it, who acts, the organization). Every path that returns true is followed.
            return true;
        }
    }
}
