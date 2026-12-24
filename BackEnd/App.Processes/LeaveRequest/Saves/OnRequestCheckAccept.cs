using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Runs when "Accept" is taken on "Request Check", before the step's Post-work.</summary>
        [Action("72ee67fe-fc52-4702-8d71-ff0f97bb8770")] // the action's Id: "Request Check" -> "Accept"
        public ActionResult OnRequestCheckAccept(ActionRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            var leave = LeaveRecord.Open(request.Context);
            leave.Outcome = "Accepted";

            // The step's Post-work (Steps/OnRequestCheckExit.cs) saves the Leave row after this code, with the step's fields.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }
    }
}
