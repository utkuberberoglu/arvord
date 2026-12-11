using App.Sdk;

namespace App.Processes.Sale
{
    /// <summary>
    /// The "Sale" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class SaleFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Customer" (Reference).</summary>
        [Field("84e9f02a-66a2-580e-bb13-8670391789c1")]
        public Reference? Customer { get; set; }
        /// <summary>"Customer": the chosen record's key (its table's PK).</summary>
        public Guid? CustomerId => Customer?.Id;

        /// <summary>"Currency" (Text).</summary>
        [Field("b1eee52b-958d-59b6-8557-0ecfc3756e3b")]
        public string? Currency { get; set; }

        /// <summary>"Contact" (Reference).</summary>
        [Field("b4f2e443-184a-4a07-96a2-73c01ee32df0")]
        public Reference? Contact { get; set; }
        /// <summary>"Contact": the chosen record's key (its table's PK).</summary>
        public Guid? ContactId => Contact?.Id;

        /// <summary>"Billing address" (Reference).</summary>
        [Field("f2267f58-a597-44ee-89b6-3eeb05334592")]
        public Reference? BillingAddress { get; set; }
        /// <summary>"Billing address": the chosen record's key (its table's PK).</summary>
        public Guid? BillingAddressId => BillingAddress?.Id;

        /// <summary>"Shipping address" (Reference).</summary>
        [Field("3ab5c9a1-bac4-436e-9637-1745456be158")]
        public Reference? ShippingAddress { get; set; }
        /// <summary>"Shipping address": the chosen record's key (its table's PK).</summary>
        public Guid? ShippingAddressId => ShippingAddress?.Id;

        /// <summary>"Payment term (days)" (Number).</summary>
        [Field("46fd940b-d075-470f-91a5-202ab7463088")]
        public long? PaymentDays { get; set; }

        /// <summary>"Their order No." (Text).</summary>
        [Field("8f673189-89a4-4e5e-923d-8dcc7c2bfa3e")]
        public string? TheirOrderNo { get; set; }

        /// <summary>"Valid until" (Date).</summary>
        [Field("0dfccf0b-3da1-4d21-ac97-1f865911f2a6")]
        public DateTime? ValidUntil { get; set; }

        /// <summary>"Lines" (Table): one LinesRow per row.</summary>
        [Field("7a6a39bf-7659-5f12-9f9f-fca461b0c2c9")]
        public List<LinesRow>? Lines { get; set; }

        /// <summary>A row of "Lines".</summary>
        public sealed class LinesRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("e795019b-23ff-58a5-8304-052d781ef16d")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("6db7f2eb-a877-4acb-8e61-28cbc2d5ea26")]
            public string? ItemName { get; set; }

            /// <summary>"Quantity" (Decimal).</summary>
            [Field("dc5dd991-3b5b-547a-9275-3a34e31cc7df")]
            public decimal? Quantity { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("6615a818-b757-4531-a67e-cbe29362a87d")]
            public string? Unit { get; set; }

            /// <summary>"Unit price" (Decimal).</summary>
            [Field("55a661cb-ca14-5d6e-9f90-87d906148708")]
            public decimal? UnitPrice { get; set; }

            /// <summary>"Disc. %" (Decimal).</summary>
            [Field("f70e1d9b-d249-4644-a978-ebd648fb95c0")]
            public decimal? DiscountPercent { get; set; }

            /// <summary>"Tax" (Text).</summary>
            [Field("1041335b-5663-4931-9bc5-227b39ee80f1")]
            public string? Tax { get; set; }

            /// <summary>"Amount" (Decimal).</summary>
            [Field("75b71f54-741c-4847-9b50-d97b9ec6dc53")]
            public decimal? Amount { get; set; }

            /// <summary>"Ready" (Decimal).</summary>
            [Field("95377fc7-7a1c-4d90-8341-25919281a0e2")]
            public decimal? Ready { get; set; }

            /// <summary>"State" (Text).</summary>
            [Field("63301945-e9ab-4b89-bb24-3bd37e71e05a")]
            public string? State { get; set; }

            /// <summary>"Tax Id" (Text).</summary>
            [Field("a44f761c-9ae0-4553-8c32-21711153c4bc")]
            public string? TaxId { get; set; }
        }

        /// <summary>"Delivery" (Table): one DeliveredRow per row.</summary>
        [Field("573a6e8b-e1ed-5834-9aae-2c97927403c0")]
        public List<DeliveredRow>? Delivered { get; set; }

        /// <summary>A row of "Delivery".</summary>
        public sealed class DeliveredRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("95be27bd-a655-5cf2-a695-ba4301400f30")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("e17eeb41-5110-4b79-98f8-68b5c47d753b")]
            public string? ItemName { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("34e68b04-b306-499d-a148-fa35b44a9131")]
            public string? Unit { get; set; }

            /// <summary>"Ordered" (Decimal).</summary>
            [Field("80b3df41-ff4f-447e-a090-d90670709d20")]
            public decimal? Ordered { get; set; }

            /// <summary>"Delivered" (Decimal).</summary>
            [Field("4484f919-1d39-4571-bf56-58eb18a51e99")]
            public decimal? DeliveredBefore { get; set; }

            /// <summary>"Remaining" (Decimal).</summary>
            [Field("e54ce308-46d2-4631-877d-d820d8d952a9")]
            public decimal? Remaining { get; set; }

            /// <summary>"Ready" (Decimal).</summary>
            [Field("5aad541e-9632-4f89-9039-e4681cef6025")]
            public decimal? Ready { get; set; }

            /// <summary>"Delivered now" (Decimal).</summary>
            [Field("abd8b4fa-6038-529c-8c9b-810f3307ab49")]
            public decimal? Quantity { get; set; }

            /// <summary>"Serial numbers" (Text).</summary>
            [Field("e6ae4862-b5de-44ea-905f-f237aeab4da6")]
            public string? SerialNumbers { get; set; }

            /// <summary>"State" (Text).</summary>
            [Field("980d8ff6-5a16-4cc0-a0f7-801394cc4bc3")]
            public string? State { get; set; }
        }

        /// <summary>"Reason" (Text).</summary>
        [Field("471e2e44-f5a0-4814-89b5-bdf2328e41f0")]
        public string? Reason { get; set; }
        // bpm:form-fields end
    }
}
