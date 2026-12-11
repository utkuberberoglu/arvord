using App.Sdk;

namespace App.Processes.Warehouses
{
    /// <summary>
    /// The "Warehouses" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class WarehousesFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Search" (Text).</summary>
        [Field("0bddff4b-62b0-45e7-b93f-21e21796ad93")]
        public string? Search { get; set; }

        /// <summary>"Warehouse" (Text).</summary>
        [Field("9b3c3d1b-a0c6-4249-9e2d-11ce2c2cdf90")]
        public string? Warehouse { get; set; }

        /// <summary>"Name" (Text).</summary>
        [Field("047736bb-f65d-4077-b4b1-ecd3266ef3c0")]
        public string? WarehouseName { get; set; }

        /// <summary>"Type" (Text).</summary>
        [Field("a1e06a13-86bf-4535-b8ef-7582f0e372de")]
        public string? WarehouseType { get; set; }

        /// <summary>"Default warehouse" (Bool).</summary>
        [Field("c6cba0cb-6f5b-4d5f-9864-86b4b2fd0d57")]
        public bool? IsDefault { get; set; }

        /// <summary>"Street" (Text).</summary>
        [Field("d3709148-cfd5-42ec-afa3-5d25ed44b226")]
        public string? Street { get; set; }

        /// <summary>"City" (Text).</summary>
        [Field("9566c509-38a8-4500-b9ac-bd95cf5c2866")]
        public string? City { get; set; }

        /// <summary>"Postcode" (Text).</summary>
        [Field("6dfb27da-8cfc-421c-9941-fc1eaed0891c")]
        public string? PostalCode { get; set; }

        /// <summary>"Region" (Text).</summary>
        [Field("72a7322b-9aa3-4adc-9bf5-9add472a541d")]
        public string? Region { get; set; }

        /// <summary>"Country" (Text).</summary>
        [Field("66d60a03-2866-44ab-a9c2-da158feed071")]
        public string? Country { get; set; }
        // bpm:form-fields end
    }
}
