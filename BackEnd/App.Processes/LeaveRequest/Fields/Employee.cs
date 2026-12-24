using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>
        /// "Employee": the person who started the process - their name shows on the page, their Id is kept in the form.
        /// Written once, at the start (where the field is read-only and still empty): every step shows the same person.
        /// </summary>
        [FieldDefault("7991ff79-e5b0-441a-908c-25b5b7cdba7f")] // the field's Id: "Employee"
        public Reference? EmployeeValue(PageRequest<LeaveRequestFormData> request)
        {
            var person = request.Context.Initiator;
            return new Reference(person.Id, person.Name);
        }
    }
}
