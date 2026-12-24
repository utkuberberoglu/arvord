using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Runs when "Reject" is taken on "Request Check", before the step's Post-work.</summary>
        [Action("04c50948-3a7d-416d-a8c8-288dc19dfe17")] // the action's Id: "Request Check" -> "Reject"
        public ActionResult OnRequestCheckReject(ActionRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            var leave = LeaveRecord.Open(request.Context);
            leave.Outcome = "Rejected";

            // The step's Post-work (Steps/OnRequestCheckExit.cs) saves the Leave row after this code, with the step's fields.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }
    }
}
