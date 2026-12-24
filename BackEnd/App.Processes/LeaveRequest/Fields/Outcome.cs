using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>"Outcome" on Result: what the manager decided, read from the Leave row Accept or Reject wrote it to.</summary>
        [FieldDefault("019d3711-32c4-4464-9a87-6325c6197bbf")] // the field's Id: "Outcome"
        public string? OutcomeValue(PageRequest<LeaveRequestFormData> request) =>
            request.Context.Data.Query<Leave>()
                .Where(r => r.Id == request.Context.InstanceId)
                .Select(r => r.Outcome)
                .FirstOrDefault();
    }
}
