using App.Sdk;

namespace App.Processes.Taxes
{
    /// <summary>
    /// The "Taxes" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class TaxesFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("a154e386-7b2b-4e06-868c-358b593543e0")]
        public string? Search { get; set; }

        /// <summary>"Tax" (Text).</summary>
        [Field("6457d572-7dde-4685-9142-6ccf8aa41a0f")]
        public string? Tax { get; set; }

        /// <summary>"Name" (Text).</summary>
        [Field("0ff6a11b-f9a9-4de5-8d9f-41fa55bbc798")]
        public string? TaxName { get; set; }

        /// <summary>"Rate %" (Decimal).</summary>
        [Field("c262fb01-f6fc-4b6a-9ae0-3ce0942c4097")]
        public decimal? Rate { get; set; }
        // bpm:form-fields end
    }
}
