using App.Sdk;

namespace App.Processes.SalesReport
{
    /// <summary>
    /// The "Sales report" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class SalesReportFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Customer" (Reference).</summary>
        [Field("58c15914-040f-594c-9655-e59fd6674759")]
        public Reference? Customer { get; set; }
        /// <summary>"Customer": the chosen record's key (its table's PK).</summary>
        public Guid? CustomerId => Customer?.Id;

        /// <summary>"Item" (Text).</summary>
        [Field("9d8961b7-7a11-4bff-a4ff-fdf78574dc7e")]
        public string? Item { get; set; }

        /// <summary>"Period" (Text).</summary>
        [Field("07394ee6-7822-4131-ba9f-a6718222cc02")]
        public string? Period { get; set; }

        /// <summary>"Show" (Text).</summary>
        [Field("edc41331-0713-47cb-9af5-54af36a1c11c")]
        public string? Show { get; set; }

        /// <summary>"From" (Date).</summary>
        [Field("47f6f21c-f463-50be-bcc0-4b3dc835b8e5")]
        public DateTime? From { get; set; }

        /// <summary>"To" (Date).</summary>
        [Field("ffe7b379-283b-51bd-b257-21d712fc605a")]
        public DateTime? To { get; set; }
        // bpm:form-fields end
    }
}
