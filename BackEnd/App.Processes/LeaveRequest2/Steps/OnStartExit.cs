using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>Runs on "Start" when the request leaves it, whatever action is taken (after the action's own handlers, before the paths are decided).</summary>
        [StepExit("3f3163ef-4aab-4ad1-9718-f5fdf155d692")] // the step's Id (TemplateWorkflowSteps.Id): "Start"; the method's name does not bind it
        public StepResult OnStartExit(StepRequest<LeaveRequest2FormData> request)
        {
            // request.Form: the process fields (set them here; they are saved).
            // request.Context.ArrivedBy: the action that brought the request here (null on the first step).
            // Return StepResult.Reject("...") to refuse: nothing is saved and the user sees the message.

            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).
            var leave = LeaveRecord.Open(request.Context);
            leave.LeaveStart = request.Form.LeaveDate ?? leave.LeaveStart;
            leave.LeaveDaysCount = request.Form.DayCount ?? leave.LeaveDaysCount;
            leave.LeaveEnd = request.Form.LeaveEndDate ?? leave.LeaveEnd;
            leave.EmployeeId = request.Form.StartedBy?.Id ?? leave.EmployeeId;
            leave.LeaveTypesId = request.Form.LeaveTypes?.Id ?? leave.LeaveTypesId;
            // bpm:fields Leave
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }
    }
}