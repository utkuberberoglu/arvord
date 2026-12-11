using App.Sdk;

namespace App.Processes.Quote
{
    /// <summary>
    /// The "Quote" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class QuoteFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Supplier" (Reference).</summary>
        [Field("87776722-9120-5405-b930-e47ddaf769de")]
        public Reference? Supplier { get; set; }
        /// <summary>"Supplier": the chosen record's key (its table's PK).</summary>
        public Guid? SupplierId => Supplier?.Id;

        /// <summary>"Currency" (Text).</summary>
        [Field("20229f01-f221-5c37-8e73-beab65f94960")]
        public string? Currency { get; set; }

        /// <summary>"Valid until" (Date).</summary>
        [Field("73ba34e5-67a1-5a4d-a3ed-08c95da9eab7")]
        public DateTime? ValidUntil { get; set; }

        /// <summary>"Prices" (Table): one LinesRow per row.</summary>
        [Field("3779c97d-04ae-55d5-af4b-0799a7ea284d")]
        public List<LinesRow>? Lines { get; set; }

        /// <summary>A row of "Prices".</summary>
        public sealed class LinesRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("7061804c-9a86-53fd-946c-f3b357f029fe")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("1a557fe8-7ea1-4b9d-82f4-ddf70b9caef7")]
            public string? ItemName { get; set; }

            /// <summary>"Unit price" (Decimal).</summary>
            [Field("bb87d3bb-4480-526f-89dc-2533d96b70c2")]
            public decimal? UnitPrice { get; set; }

            /// <summary>"For quantity" (Decimal).</summary>
            [Field("6eb9fb77-734a-5730-be09-b0030c6c1653")]
            public decimal? Quantity { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("6f28490c-36ba-491c-bc3d-f805a3022251")]
            public string? Unit { get; set; }
        }

        /// <summary>"Note" (Text).</summary>
        [Field("b8baa8ee-7052-53e5-93c0-2eb3661cc4f3")]
        public string? Note { get; set; }
        // bpm:form-fields end
    }
}
