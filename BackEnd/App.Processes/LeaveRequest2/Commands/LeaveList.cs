using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>
        /// The rows of the page's list "leaveList", from the Leave table.
        /// Written by the page designer; yours to change.
        /// </summary>
        [Command("leaveList", ReadOnly = true)] // the name the page calls it by: <bpm-list command="leaveList">
        public object LeaveList(CommandRequest<LeaveRequest2FormData> request)
        {
            return request.Context.Data.Query<Leave>()
                .OrderBy(r => r.EmployeeId)
                .Select(r => new { r.Id, r.LeaveStart, r.LeaveEnd, r.IsAccepted, r.LeaveTypesId, r.EmployeeId, LeaveTypesLeaveType = request.Context.Data.Query<LeaveTypes>().Where(x => x.Id == r.LeaveTypesId).Select(x => x.LeaveType).FirstOrDefault(), EmployeeUsername = request.Context.Query<User>().Where(x => x.Id == r.EmployeeId).Select(x => x.Username).FirstOrDefault() })
                .ToList();
        }
    }
}
