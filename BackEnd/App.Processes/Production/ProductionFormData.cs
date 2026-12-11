using App.Sdk;

namespace App.Processes.Production
{
    /// <summary>
    /// The "Produce" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class ProductionFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Item" (Text).</summary>
        [Field("c2bfaa91-6c66-53c9-9869-c7acef9455b0")]
        public string? ItemCode { get; set; }

        /// <summary>"Name" (Text).</summary>
        [Field("7e4a36e8-05ea-4825-9e9a-37f79de48cfd")]
        public string? ItemName { get; set; }

        /// <summary>"Recipe" (Reference).</summary>
        [Field("90161309-dc0d-4cc1-b411-319831f28904")]
        public Reference? Recipe { get; set; }
        /// <summary>"Recipe": the chosen record's key (its table's PK).</summary>
        public Guid? RecipeId => Recipe?.Id;

        /// <summary>"Quantity" (Decimal).</summary>
        [Field("ce4d5a05-71aa-5fff-a1e7-5e29e23904b4")]
        public decimal? Quantity { get; set; }

        /// <summary>"Unit" (Text).</summary>
        [Field("06613f40-f5b0-4f48-8381-cdb2e4bbf92c")]
        public string? Unit { get; set; }

        /// <summary>"Parts it will take" (Table): one PartsRow per row.</summary>
        [Field("46197c95-d9f0-452b-bdf4-2ee95257713d")]
        public List<PartsRow>? Parts { get; set; }

        /// <summary>A row of "Parts it will take".</summary>
        public sealed class PartsRow
        {
            /// <summary>"Code" (Text).</summary>
            [Field("751ffd35-f698-4415-a046-1adf6a67466c")]
            public string? Code { get; set; }

            /// <summary>"Part" (Text).</summary>
            [Field("9c86dabc-d6da-40a2-b702-a90889df2a3c")]
            public string? Part { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("8bd4ed00-f637-4da8-9882-58d845e41584")]
            public string? Unit { get; set; }

            /// <summary>"Needed" (Decimal).</summary>
            [Field("2fdf8052-7d40-43d0-8320-6fa2d4ad0c58")]
            public decimal? Needed { get; set; }

            /// <summary>"Ready" (Decimal).</summary>
            [Field("4b674edc-f391-4ca6-bda6-8c3e46d0e3ff")]
            public decimal? Ready { get; set; }

            /// <summary>"State" (Text).</summary>
            [Field("5fe46d53-2ef3-478c-9245-bd459c751c2a")]
            public string? State { get; set; }
        }

        /// <summary>"Alternates chosen" (Table): one InsteadRow per row.</summary>
        [Field("2f074c51-546e-4e23-83a8-6a4bb433fcb2")]
        public List<InsteadRow>? Instead { get; set; }

        /// <summary>A row of "Alternates chosen".</summary>
        public sealed class InsteadRow
        {
            /// <summary>"Part" (Text).</summary>
            [Field("f8d04e67-0e2c-4577-b866-646e068a9b0b")]
            public string? Part { get; set; }

            /// <summary>"Use instead" (Text).</summary>
            [Field("f4854c34-a623-46a8-8cfc-a2438ac47805")]
            public string? UseInstead { get; set; }
        }

        /// <summary>"Runs" (Table): one RunsRow per row.</summary>
        [Field("49712f79-c636-42c4-9be8-479e4bcc20f1")]
        public List<RunsRow>? Runs { get; set; }

        /// <summary>A row of "Runs".</summary>
        public sealed class RunsRow
        {
            /// <summary>"Run" (Number).</summary>
            [Field("a85f30f7-b958-4e3f-a6f5-8d36f55efc0c")]
            public long? No { get; set; }

            /// <summary>"Started" (Text).</summary>
            [Field("c59cddfd-f990-42ae-81e8-004d7008c7ba")]
            public string? Started { get; set; }

            /// <summary>"Finished" (Text).</summary>
            [Field("391bde55-7878-451d-88ea-b57374214099")]
            public string? Finished { get; set; }

            /// <summary>"By" (Text).</summary>
            [Field("b4eaa730-d582-4232-9b56-51575dc65c9a")]
            public string? By { get; set; }

            /// <summary>"Good" (Decimal).</summary>
            [Field("c4809598-f692-4585-ac85-54b0152db887")]
            public decimal? Good { get; set; }

            /// <summary>"Scrap" (Decimal).</summary>
            [Field("4c5b632a-d72c-413b-b7a8-e357e0591715")]
            public decimal? Scrap { get; set; }

            /// <summary>"Performance %" (Number).</summary>
            [Field("ac70f893-7b26-4f36-a4e7-f6f7e54f9020")]
            public long? Performance { get; set; }

            /// <summary>"Quality %" (Number).</summary>
            [Field("a531a5ce-6662-444b-af5e-7404864feddb")]
            public long? Quality { get; set; }
        }

        /// <summary>"Parts taken for this order" (Table): one TakenRow per row.</summary>
        [Field("9273ffe4-65e8-4010-8f90-205a33a2cd8e")]
        public List<TakenRow>? Taken { get; set; }

        /// <summary>A row of "Parts taken for this order".</summary>
        public sealed class TakenRow
        {
            /// <summary>"Code" (Text).</summary>
            [Field("27b154c9-7f39-4885-835b-e29ba1aff8e2")]
            public string? Code { get; set; }

            /// <summary>"Part" (Text).</summary>
            [Field("7fdbc915-a057-4d4f-b1b1-1e11f01e1748")]
            public string? Part { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("d18037d7-eed8-4c35-be36-9b1a3ebc062b")]
            public string? Unit { get; set; }

            /// <summary>"Taken" (Decimal).</summary>
            [Field("3f50459d-15de-4ae2-8a87-e56eda9685b9")]
            public decimal? Quantity { get; set; }

            /// <summary>"In place of" (Text).</summary>
            [Field("a14a1391-bf6b-4a1d-9f05-c8993ecb9597")]
            public string? InPlaceOf { get; set; }

            /// <summary>"Lot" (Text).</summary>
            [Field("9399602b-b35f-4dab-b7aa-b2165ad52b1e")]
            public string? Lot { get; set; }
        }
        // bpm:form-fields end
    }
}
