using App.Sdk;

namespace App.Processes.Prices
{
    /// <summary>
    /// The "Prices" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class PricesFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("6e2e461f-e55f-5524-b273-c07643553fd6")]
        public string? Search { get; set; }

        /// <summary>"Currency" (Text).</summary>
        [Field("be01fb49-9896-4754-a28c-74eef4bdcd53")]
        public string? Currency { get; set; }

        /// <summary>"Only valid" (Bool).</summary>
        [Field("aa6354c2-7fb3-54e0-9c58-f09a6e903381")]
        public bool? OnlyValid { get; set; }
        // bpm:form-fields end
    }
}
