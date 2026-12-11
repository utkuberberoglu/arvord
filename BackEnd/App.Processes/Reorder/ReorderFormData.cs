using App.Sdk;

namespace App.Processes.Reorder
{
    /// <summary>
    /// The "Reorder suggestions" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class ReorderFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("1d0f86a6-7f46-44d9-8e5a-1df9b1044cf9")]
        public string? Search { get; set; }

        /// <summary>"Warehouse" (Text).</summary>
        [Field("6828afa8-4f0c-486d-b8ec-3fd6786edc90")]
        public string? Warehouse { get; set; }

        /// <summary>"Supplier" (Reference).</summary>
        [Field("5d152006-0b57-4adc-8cf8-e944d0f1ab2f")]
        public Reference? Supplier { get; set; }
        /// <summary>"Supplier": the chosen record's key (its table's PK).</summary>
        public Guid? SupplierId => Supplier?.Id;
        // bpm:form-fields end
    }
}
