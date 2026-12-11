using App.Sdk;

namespace App.Processes.StockReport
{
    /// <summary>
    /// The "Stock report" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class StockReportFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("bb614b9a-a016-54c5-b7a1-78688a2eb342")]
        public string? Search { get; set; }

        /// <summary>"Show" (Text).</summary>
        [Field("ce621c92-b554-5b02-97d5-217514280811")]
        public string? Show { get; set; }

        /// <summary>"Warehouse" (Text).</summary>
        [Field("eef86656-9cfd-4fc8-a4eb-1ce9cbdb56bf")]
        public string? Warehouse { get; set; }
        // bpm:form-fields end
    }
}
