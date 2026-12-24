using App.Sdk;

namespace App.Processes.Purchase
{
    /// <summary>
    /// The "Buy" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class PurchaseFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Supplier" (Reference).</summary>
        [Field("45fe81c6-9d1a-57cb-9a30-9e939b18f0b6")]
        public Reference? Supplier { get; set; }
        /// <summary>"Supplier": the chosen record's key (its table's PK).</summary>
        public Guid? SupplierId => Supplier?.Id;

        /// <summary>"Currency" (Text).</summary>
        [Field("f455bea6-81f6-520d-9c8d-5936bc165ffe")]
        public string? Currency { get; set; }

        /// <summary>"Contact" (Reference).</summary>
        [Field("f39c8539-a760-43b5-96cb-483c2aaa4e5f")]
        public Reference? Contact { get; set; }
        /// <summary>"Contact": the chosen record's key (its table's PK).</summary>
        public Guid? ContactId => Contact?.Id;

        /// <summary>"Payment term (days)" (Number).</summary>
        [Field("4a5a2674-bf9c-46f2-93c2-542a60c5187c")]
        public long? PaymentDays { get; set; }

        /// <summary>"Their reference" (Text).</summary>
        [Field("b86d3285-eda3-4a71-a102-76b5bcbd8fa2")]
        public string? TheirReference { get; set; }

        /// <summary>"Valid until" (Date).</summary>
        [Field("3001cb5a-3785-4f71-879c-a28cea2adbbd")]
        public DateTime? ValidUntil { get; set; }

        /// <summary>"Lines" (Table): one LinesRow per row.</summary>
        [Field("5ec7377f-4e66-5064-a225-7bb288eea45e")]
        public List<LinesRow>? Lines { get; set; }

        /// <summary>A row of "Lines".</summary>
        public sealed class LinesRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("d2c624be-23f9-5b1c-b24d-181f23288183")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("68b7ee3a-4bf9-466e-89c9-688e531efdfa")]
            public string? ItemName { get; set; }

            /// <summary>"Quantity" (Decimal).</summary>
            [Field("5b4204bd-cd82-5de4-a795-9a7e45cc4807")]
            public decimal? Quantity { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("97fd8b96-da27-422a-9c54-c53f739bcdb6")]
            public string? Unit { get; set; }

            /// <summary>"Unit price" (Decimal).</summary>
            [Field("9184f193-8a3f-55c8-a2dd-becbdc325e76")]
            public decimal? UnitPrice { get; set; }

            /// <summary>"Disc. %" (Decimal).</summary>
            [Field("c698e685-3073-4cc4-a7d9-5ad080f43a13")]
            public decimal? DiscountPercent { get; set; }

            /// <summary>"Tax" (Text).</summary>
            [Field("b5f3aad2-d430-4cd0-bd1f-f6cda755f2d2")]
            public string? Tax { get; set; }

            /// <summary>"Amount" (Decimal).</summary>
            [Field("f112802d-e077-4cbe-a642-79e1684d321a")]
            public decimal? Amount { get; set; }

            /// <summary>"Tax Id" (Text).</summary>
            [Field("c175c108-9afc-41fa-984f-8c1205dfdf15")]
            public string? TaxId { get; set; }
        }

        /// <summary>"Receiving" (Table): one ReceivedRow per row.</summary>
        [Field("ea54e96e-fe89-5959-8e54-0bdf0b80f679")]
        public List<ReceivedRow>? Received { get; set; }

        /// <summary>A row of "Receiving".</summary>
        public sealed class ReceivedRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("23bb57c3-3ad5-5d44-82f7-fefa264e59dd")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("5a4b660e-5df6-4a2e-b2d8-eb7fac74cab1")]
            public string? ItemName { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("7e182678-102a-4b43-aa03-27b72f2f7dad")]
            public string? Unit { get; set; }

            /// <summary>"Ordered" (Decimal).</summary>
            [Field("93c74403-4478-4dde-bf48-6891017d088c")]
            public decimal? Ordered { get; set; }

            /// <summary>"Received" (Decimal).</summary>
            [Field("22813f4d-337b-4e81-a241-154788b651ae")]
            public decimal? ReceivedBefore { get; set; }

            /// <summary>"Remaining" (Decimal).</summary>
            [Field("d0f7f1a3-a511-4ef7-9f27-90c570a6322b")]
            public decimal? Remaining { get; set; }

            /// <summary>"Received now" (Decimal).</summary>
            [Field("cf8593ea-f844-5264-922f-87c274e86859")]
            public decimal? Quantity { get; set; }

            /// <summary>"Supplier lot" (Text).</summary>
            [Field("e49ad8c9-c9b2-4d84-bc29-8c1cce8cc3f3")]
            public string? SupplierLot { get; set; }

            /// <summary>"Expiry" (Date).</summary>
            [Field("af571d19-64ed-4adf-98d8-03458106585f")]
            public DateTime? ExpiresOn { get; set; }

            /// <summary>"Lot or serial" (Text).</summary>
            [Field("cf703dce-0d2f-4594-8f95-a4506beccbfd")]
            public string? Lots { get; set; }
        }

        /// <summary>"Reason" (Text).</summary>
        [Field("99cf62bc-c553-40ec-935c-e84222f04e35")]
        public string? Reason { get; set; }
        // bpm:form-fields end
    }
}
