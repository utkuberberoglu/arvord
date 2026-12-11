using App.Sdk;

namespace App.Processes.StockCount
{
    /// <summary>
    /// The "Count" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class StockCountFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Warehouse" (Reference).</summary>
        [Field("e45288c7-9116-42fb-accd-43eaf072e533")]
        public Reference? Warehouse { get; set; }
        /// <summary>"Warehouse": the chosen record's key (its table's PK).</summary>
        public Guid? WarehouseId => Warehouse?.Id;

        /// <summary>"Lines" (Table): one LinesRow per row.</summary>
        [Field("0f29da7e-0a81-4144-91b8-f21199f9acb5")]
        public List<LinesRow>? Lines { get; set; }

        /// <summary>A row of "Lines".</summary>
        public sealed class LinesRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("f74d705b-0d21-416a-972a-2952b45de2ee")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("9d28c9c8-71e0-4190-aef1-eaeec7f62978")]
            public string? ItemName { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("aa4b5aca-0a51-4c43-8d26-61c937ffda8c")]
            public string? Unit { get; set; }

            /// <summary>"Book" (Decimal).</summary>
            [Field("d4e857cf-3eeb-431b-80b7-9e3631cba6b3")]
            public decimal? Book { get; set; }

            /// <summary>"Counted" (Decimal).</summary>
            [Field("ef435d16-8381-400a-a298-2a78a2ff11b5")]
            public decimal? Counted { get; set; }

            /// <summary>"Difference" (Text).</summary>
            [Field("d45427e3-c183-401e-a9f1-a36f15fde6b6")]
            public string? Difference { get; set; }

            /// <summary>"Reason" (Text).</summary>
            [Field("a4d0c98b-6556-4ee5-9e60-96297c055e16")]
            public string? Reason { get; set; }
        }

        /// <summary>"Reason" (Text).</summary>
        [Field("02aae75a-3674-4e0e-8123-160aef23bae7")]
        public string? ApproverReason { get; set; }
        // bpm:form-fields end
    }
}
