using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    public sealed partial class LeaveRequest2Process
    {
        /// <summary>
        /// "Started by": the person who started the process - their name shows on the page, their Id is kept in the form.
        /// Written once, at the start (where the field is read-only and still empty): every step shows the same person.
        /// Written by the page designer; yours to change.
        /// </summary>
        [FieldDefault("270351a9-d66a-4808-bfa1-b0b3f3d32d54")] // the field's Id: "Started by"
        public Reference? StartedByValue(PageRequest<LeaveRequest2FormData> request)
        {
            var person = request.Context.Initiator;
            return new Reference(person.Id, person.Name);
        }
    }
}
