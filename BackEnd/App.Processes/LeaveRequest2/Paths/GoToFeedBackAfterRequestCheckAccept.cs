using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>"Request Check" --Accept--> "FeedBack". Return true to follow this path.</summary>
        [Transition("744efd50-43e0-4155-80b4-37ebc06b1250")] // this path's Id (TemplateWorkflowTransitions.Id): "Request Check" --Accept--> "FeedBack"; the method's name does not bind it
        public bool GoToFeedBackAfterRequestCheckAccept(TransitionRequest<LeaveRequest2FormData> request)
        {
            // TODO: decide from request.Form (the process fields) and request.Context
            // (who started it, who acts, the organization). Every path that returns true is followed.
            return true;
        }
    }
}
