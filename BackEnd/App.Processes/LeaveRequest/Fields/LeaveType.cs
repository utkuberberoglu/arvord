using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>The choices of "Leave type": LeaveType rows still in use, searched as the person types.</summary>
        [Lookup("46c27f39-75d6-4183-8038-78f9b2fd9ead")] // the field's Id: "Leave type"
        public IEnumerable<LookupItem<LeaveRequestFormData>> LeaveTypeChoices(LookupRequest<LeaveRequestFormData> request)
        {
            var typed = request.Query;
            return request.Context.Data.Query<LeaveType>()
                .Where(r => !r.IsDeleted)
                .Where(r => r.Name.Contains(typed))
                .OrderBy(r => r.Name)
                .Take(50) // the first 50 that match what is typed
                .Select(r => new { r.Id, r.Name })
                .ToList()
                .Select(r => new LookupItem<LeaveRequestFormData>(new Reference(r.Id, r.Name), r.Name));
        }
    }
}
