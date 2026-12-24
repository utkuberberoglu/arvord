using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Day count is worked out from the two dates, both days counted; nobody types it.</summary>
        [FieldStates]
        public void States(PageRequest<LeaveRequestFormData> request)
        {
            request.Computed(f => f.DayCount);
            var form = request.Form;
            form.DayCount = form.StartDate is { } start && form.EndDate is { } end && end >= start
                ? (decimal)(end - start).TotalDays + 1
                : null;
        }

        /// <summary>The end is not before the start; a rejection says why; a note fits its column.</summary>
        [Validate]
        public void Check(ValidationRequest<LeaveRequestFormData> request)
        {
            var form = request.Form;
            if (form.StartDate is { } start && form.EndDate is { } end && end < start)
                request.Error(f => f.EndDate, "It is before the start date.");
            if (request.Context.ActionId == RejectActionId && string.IsNullOrWhiteSpace(form.CheckNote))
                request.Error(f => f.CheckNote, "Write why the leave is rejected.");
            if (form.CheckNote?.Length > Leave.CheckNoteLength)
                request.Error(f => f.CheckNote, $"It can be at most {Leave.CheckNoteLength} characters long.");
        }
    }
}
