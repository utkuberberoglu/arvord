using App.Sdk;

namespace App.Processes.Companies
{
    /// <summary>
    /// The "Companies" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class CompaniesFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("bfa99ca4-8d2a-4bb7-8f3f-345c8c8ce74d")]
        public string? Search { get; set; }

        /// <summary>"Show" (Text).</summary>
        [Field("d8a8021f-8b1c-4391-bb37-9465a613b1f6")]
        public string? Show { get; set; }

        /// <summary>"Owner" (Reference).</summary>
        [Field("661e30aa-d92e-4c82-a116-c8d04a95489a")]
        public Reference? Owner { get; set; }
        /// <summary>"Owner": the chosen record's key (its table's PK).</summary>
        public Guid? OwnerId => Owner?.Id;
        // bpm:form-fields end
    }
}
