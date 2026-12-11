using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    /// <summary>
    /// "Leave Request2" process code, tied to the design by GUID. Paths/ holds one file per path
    /// condition; action handlers ([Action("action-guid")]) can go in their own files too.
    /// </summary>
    [Process("3d30d55d-042c-45a4-b6ec-663291251c51")]
    public sealed partial class LeaveRequest2Process : ProcessDefinition<LeaveRequest2FormData>
    {

        [FieldStates]
        public void States(PageRequest<LeaveRequest2FormData> request)
        {
            request.Computed(f => f.DayCount);   // the field becomes read-only; this code gives its value

            var form = request.Form;
            form.DayCount = form.LeaveDate is { } start && form.LeaveEndDate is { } end && end >= start
                ? (decimal)(end - start).TotalDays + 1   // both days included
                : null;
        }
    }

}
