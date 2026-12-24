using App.Sdk;
using App.Sdk.Tables;
using System.Globalization;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>
        /// The employee's other leaves, newest first, with their outcome: the page's list "Other leaves", and its calendar
        /// (page.js), which marks each one from Start to End.
        /// </summary>
        [Command("myLeaves", ReadOnly = true)] // the name the page calls it by: <bpm-list command="myLeaves">
        public object MyLeaves(CommandRequest<LeaveRequestFormData> request)
        {
            var process = request.Context.InstanceId;
            var person = request.Context.Initiator.Id;
            var rows = (from l in request.Context.Data.Query<Leave>()
                        join i in request.Context.Query<WorkflowInstance>() on l.Id equals i.Id
                        where i.InitiatorUserId == person && l.Id != process
                        orderby l.StartDate descending
                        select new { l.Id, i.RequestNumber, i.Status, Type = l.LeaveType.Name, l.StartDate, l.EndDate, l.Days, l.Outcome })
                .Take(20)
                .ToList();
            return rows.Select(r => new
            {
                r.Id,
                No = r.RequestNumber,
                r.Type,
                From = Day(r.StartDate),
                To = Day(r.EndDate),
                Start = r.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                End = r.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Days = r.Days.ToString("0.##", CultureInfo.InvariantCulture),
                Outcome = r.Status == "Cancelled" ? new CellState("Cancelled", StateTone.Stopped)
                    : r.Outcome == "Accepted" ? new CellState("Accepted", StateTone.Done)
                    : r.Outcome == "Rejected" ? new CellState("Rejected", StateTone.Stopped)
                    : new CellState("Waiting", StateTone.Waiting)
            });
        }

        private static string Day(DateTime date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
    }
}
