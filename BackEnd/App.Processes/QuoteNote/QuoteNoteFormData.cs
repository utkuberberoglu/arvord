using App.Sdk;

namespace App.Processes.QuoteNote
{
    /// <summary>
    /// The "Add note to a quote" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class QuoteNoteFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Quote" (Reference).</summary>
        [Field("8cb5394b-0cf0-5ea9-a5a7-db041576983c")]
        public Reference? Quote { get; set; }
        /// <summary>"Quote": the chosen record's key (its table's PK).</summary>
        public Guid? QuoteId => Quote?.Id;

        /// <summary>"Note" (Text).</summary>
        [Field("8875382e-9e1f-5b03-97bd-d5151496ef68")]
        public string? Note { get; set; }

        /// <summary>"Take this price out of use" (Bool).</summary>
        [Field("c5a2f0d4-7b1e-5c39-9e42-6d8a3b17f0c1")]
        public bool? RemoveFromUse { get; set; }
        // bpm:form-fields end
    }
}
