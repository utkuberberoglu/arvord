using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>Runs when "Accept" is taken on "Request Check", before the step's Post-work.</summary>
        [Action("8759c343-66de-4c16-aa30-422d2b59d62d")] // the action's Id: "Request Check" -> "Accept"
        public ActionResult OnRequestCheckAccept(ActionRequest<LeaveRequest2FormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            // Runs before the step's Post-work: where a Post-work first makes the row, the row is not there yet.
            var leave = LeaveRecord.Open(request.Context);
            leave.IsAccepted = true;

            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }
    }
}
