using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>Runs when "Send" is taken on "Start", before the step's Post-work.</summary>
        [Action("e41f612f-4492-4734-96f6-aebded973f42")] // the action's Id: "Start" -> "Send"
        public ActionResult OnStartSend(ActionRequest<LeaveRequest2FormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            var leave = LeaveRecord.Open(request.Context);
            // e.g. leave.IsAccepted = true;

            // The step's Post-work (Steps/OnStartExit.cs) saves the Leave row after this code, with the step's fields.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }
    }
}
