using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>"Request Check" --Reject--> "FeedBack". Return true to follow this path.</summary>
        [Transition("e7c90efc-0c2e-476a-a4ab-cdb222e00678")] // this path's Id (TemplateWorkflowTransitions.Id): "Request Check" --Reject--> "FeedBack"; the method's name does not bind it
        public bool GoToFeedBackAfterRequestCheckReject(TransitionRequest<LeaveRequest2FormData> request)
        {
            // TODO: decide from request.Form (the process fields) and request.Context
            // (who started it, who acts, the organization). Every path that returns true is followed.
            return true;
        }
    }
}
