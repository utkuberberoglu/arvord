using App.Sdk;

namespace App.Processes.PriceLists
{
    /// <summary>
    /// The "Price lists" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class PriceListsFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("699caf5b-bd48-42cc-988d-7815dc64e236")]
        public string? Search { get; set; }

        /// <summary>"Price list" (Text).</summary>
        [Field("1978a9d4-361f-44ec-b22b-f42d9b98318f")]
        public string? PriceList { get; set; }

        /// <summary>"Name" (Text).</summary>
        [Field("6b9a3410-bded-4da9-9a2a-4c751befa468")]
        public string? ListName { get; set; }

        /// <summary>"Currency" (Text).</summary>
        [Field("07a4eea8-b685-49b2-a376-dc93ce57b153")]
        public string? Currency { get; set; }
        // bpm:form-fields end
    }
}
