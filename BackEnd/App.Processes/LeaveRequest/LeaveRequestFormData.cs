using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>The fields of the "Leave Request" process: request.Form in its code.</summary>
    public sealed class LeaveRequestFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Employee" (Reference).</summary>
        [Field("7991ff79-e5b0-441a-908c-25b5b7cdba7f")]
        public Reference? Employee { get; set; }
        /// <summary>"Employee": the chosen record's Id.</summary>
        public Guid? EmployeeId => Employee?.Id;

        /// <summary>"Leave type" (Reference).</summary>
        [Field("46c27f39-75d6-4183-8038-78f9b2fd9ead")]
        public Reference? LeaveType { get; set; }
        /// <summary>"Leave type": the chosen record's Id.</summary>
        public Guid? LeaveTypeId => LeaveType?.Id;

        /// <summary>"Start date" (Date).</summary>
        [Field("bf133fd7-0707-4b6d-a60a-a9fbabbe3ac6")]
        public DateTime? StartDate { get; set; }

        /// <summary>"End date" (Date).</summary>
        [Field("da38ea16-1885-446d-b456-e0ecfac6b299")]
        public DateTime? EndDate { get; set; }

        /// <summary>"Day count" (Decimal).</summary>
        [Field("65c79848-bd8c-418e-9a9c-03f8f5fac81c")]
        public decimal? DayCount { get; set; }

        /// <summary>"Check note" (Text).</summary>
        [Field("8eec90dc-1520-427d-98da-1988680955f3")]
        public string? CheckNote { get; set; }

        /// <summary>"Outcome" (Text).</summary>
        [Field("019d3711-32c4-4464-9a87-6325c6197bbf")]
        public string? Outcome { get; set; }
        // bpm:form-fields end
    }
}
