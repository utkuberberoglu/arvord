using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    /// <summary>
    /// The "Leave Request2" process data (WorkflowInstances.FormData), typed: what request.Form
    /// gives the process code. Yours to edit (helpers, computed values). The fields are
    /// properties tied by [Field("field-guid")], in the block below: the page designer rewrites only that
    /// block, so your own members outside it are never overwritten.
    /// </summary>
    public sealed partial class LeaveRequest2FormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Leave Start Date" (Date).</summary>
        [Field("546d0755-7cc9-4fee-bdb2-c0abdcf3f599")]
        public DateTime? LeaveDate { get; set; }

        /// <summary>"Leave End Date" (Date).</summary>
        [Field("6e45752c-6b84-454c-b8ec-16df6b6b832e")]
        public DateTime? LeaveEndDate { get; set; }

        /// <summary>"Day Count" (Decimal).</summary>
        [Field("d2f5ae06-cffd-416e-996c-d5076f218043")]
        public decimal? DayCount { get; set; }

        /// <summary>"Started by" (Reference).</summary>
        [Field("270351a9-d66a-4808-bfa1-b0b3f3d32d54")]
        public Reference? StartedBy { get; set; }
        /// <summary>"Started by": the chosen record's Id.</summary>
        public Guid? StartedById => StartedBy?.Id;

        /// <summary>"LeaveTypes" (Reference).</summary>
        [Field("0a21300c-7242-466b-9dff-46158d967a05")]
        public Reference? LeaveTypes { get; set; }
        /// <summary>"LeaveTypes": the chosen record's Id.</summary>
        public Guid? LeaveTypesId => LeaveTypes?.Id;
        // bpm:form-fields end
    }
}
