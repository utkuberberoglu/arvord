using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>
        /// The choices of "LeaveTypes": LeaveTypes rows, searched as the person types.
        /// Written by the page designer; yours to change.
        /// </summary>
        [Lookup("0a21300c-7242-466b-9dff-46158d967a05")] // the field's Id: "LeaveTypes"
        public IEnumerable<LookupItem<LeaveRequest2FormData>> LeaveTypesChoices(LookupRequest<LeaveRequest2FormData> request)
        {
            var typed = request.Query;
            return request.Context.Data.Query<LeaveTypes>()
                .Where(r => r.LeaveType.Contains(typed))
                .OrderBy(r => r.LeaveType)
                .Take(50) // the first 50 that match what is typed
                .Select(r => new { r.Id, r.LeaveType })
                .ToList()
                .Select(r => new LookupItem<LeaveRequest2FormData>(new Reference(r.Id, r.LeaveType), r.LeaveType));
        }

        /// <summary>
        /// "LeaveTypes" where it is read-only and still empty: the first LeaveTypes row.
        /// Written by the page designer; yours to change.
        /// </summary>
        [FieldDefault("0a21300c-7242-466b-9dff-46158d967a05")] // the field's Id: "LeaveTypes"
        public Reference? LeaveTypesValue(PageRequest<LeaveRequest2FormData> request)
        {
            var row = request.Context.Data.Query<LeaveTypes>()
                .OrderBy(r => r.LeaveType) // to take another row, add a .Where(r => ...)
                .Select(r => new { r.Id, r.LeaveType })
                .FirstOrDefault();
            return row is null ? null : new Reference(row.Id, row.LeaveType);
        }
    }
}
