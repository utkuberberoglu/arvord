using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Processes.LeaveRequest2
{
    /// <summary>
    /// This process's Leave row - the row whose Id is the process's Id, so no column holds the process. A step
    /// writes it in its Post-work (Steps/On&lt;Step&gt;Exit.cs): var leave = LeaveRecord.Open(request.Context); the
    /// columns that step writes; LeaveRecord.Save(request.Context, leave) - the page designer writes those lines for
    /// a field written to Leave on a step. An action's code uses them the same way. Written by the page designer;
    /// yours to change.
    /// </summary>
    public static class LeaveRecord
    {
        /// <summary>
        /// Opens the row: as it was last saved, or a new one while this process has none. A press of a button opens it once:
        /// the action's code and the step's Post-work get the same row, so what the action sets is saved with the step's fields.
        /// </summary>
        public static Leave Open(IFlowContext context) =>
            Opened.GetValue(context.Data, _ =>
                context.Data.Set<Leave>().Find(context.InstanceId) ?? new Leave { Id = context.InstanceId });

        // The row each press of a button opened (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, Leave> Opened = new();

        /// <summary>
        /// Saves the row and answers null. A new row is saved only with every required column filled: when one is
        /// empty, Save answers why and the step returns that answer - the person sees the sentence on the page and
        /// nothing is saved.
        /// </summary>
        public static StepResult? Save(IFlowContext context, Leave leave)
        {
            var rows = context.Data.Set<Leave>();
            if (rows.Find(leave.Id) is not null)
            {
                rows.Update(leave);
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is refused, never stored.
            // Where 0 is a real value, change its line.
            if (leave.LeaveStart == default) return NotSaved("Leave start must be filled.");
            if (leave.LeaveEnd == default) return NotSaved("Leave end must be filled.");
            if (leave.LeaveTypesId == default) return NotSaved("Leave types must be filled.");
            if (leave.EmployeeId == default) return NotSaved("Employee must be filled.");
            rows.Add(leave);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }
}
