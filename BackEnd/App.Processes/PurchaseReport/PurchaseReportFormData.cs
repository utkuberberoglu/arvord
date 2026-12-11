using App.Sdk;

namespace App.Processes.PurchaseReport
{
    /// <summary>
    /// The "Purchase report" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class PurchaseReportFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Supplier" (Reference).</summary>
        [Field("80067fc8-3a73-5cd1-a502-7f52135468a0")]
        public Reference? Supplier { get; set; }
        /// <summary>"Supplier": the chosen record's key (its table's PK).</summary>
        public Guid? SupplierId => Supplier?.Id;

        /// <summary>"Item" (Text).</summary>
        [Field("fd0d3bde-fffb-4bac-981d-66ab157aa9f9")]
        public string? Item { get; set; }

        /// <summary>"Period" (Text).</summary>
        [Field("4d92d302-75ce-4609-94ac-4907347f7d58")]
        public string? Period { get; set; }

        /// <summary>"Show" (Text).</summary>
        [Field("14086be0-907f-4949-82cf-b7a5ce91eab7")]
        public string? Show { get; set; }

        /// <summary>"From" (Date).</summary>
        [Field("b6dc489d-13a9-5001-9f72-abb3aed5954c")]
        public DateTime? From { get; set; }

        /// <summary>"To" (Date).</summary>
        [Field("ac525c68-5261-5566-8b22-50c016f20324")]
        public DateTime? To { get; set; }
        // bpm:form-fields end
    }
}
