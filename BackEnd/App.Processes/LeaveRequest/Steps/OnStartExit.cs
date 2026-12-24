using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Post-work of "Start": runs when the step is left, whatever the action - after the action's own code, before the paths.</summary>
        [StepExit("89f85985-cbf2-4a06-a413-7e002d93dae6")] // the step's Id: "Start"
        public StepResult OnStartExit(StepRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            // To stop the action, return StepResult.Reject("your sentence"): the person sees the sentence and nothing is saved.

            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).
            var leave = LeaveRecord.Open(request.Context);
            leave.LeaveTypeId = request.Form.LeaveType?.Id ?? leave.LeaveTypeId;
            leave.StartDate = request.Form.StartDate ?? leave.StartDate;
            leave.EndDate = request.Form.EndDate ?? leave.EndDate;
            leave.Days = request.Form.DayCount ?? leave.Days;
            // bpm:fields Leave
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }
    }
}
