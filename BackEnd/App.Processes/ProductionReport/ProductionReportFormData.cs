using App.Sdk;

namespace App.Processes.ProductionReport
{
    /// <summary>
    /// The "Production report" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class ProductionReportFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Item" (Text).</summary>
        [Field("e4c4e289-d4d7-50c0-b5ee-2baa2ab00cc8")]
        public string? ItemCode { get; set; }

        /// <summary>"Period" (Text).</summary>
        [Field("de19f904-b7d8-4f5e-af48-378de7a6d716")]
        public string? Period { get; set; }

        /// <summary>"Show" (Text).</summary>
        [Field("fdf56493-da99-4d4e-86c3-11a9842d3194")]
        public string? Show { get; set; }

        /// <summary>"From" (Date).</summary>
        [Field("0aca4024-3e04-5cf6-8a1c-7f7d5262142a")]
        public DateTime? From { get; set; }

        /// <summary>"To" (Date).</summary>
        [Field("347ccf93-f6fb-50c4-9c26-cc3aea8d6eef")]
        public DateTime? To { get; set; }
        // bpm:form-fields end
    }
}
