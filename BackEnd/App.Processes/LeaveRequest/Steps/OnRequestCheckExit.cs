using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Post-work of "Request Check": runs when the step is left, whatever the action - after the action's own code, before the paths.</summary>
        [StepExit("88aa1bd8-ad93-4205-a8bc-db145bed0e8f")] // the step's Id: "Request Check"
        public StepResult OnRequestCheckExit(StepRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            // To stop the action, return StepResult.Reject("your sentence"): the person sees the sentence and nothing is saved.

            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).
            var leave = LeaveRecord.Open(request.Context);
            leave.CheckNote = request.Form.CheckNote;
            // bpm:fields Leave
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }
    }
}
