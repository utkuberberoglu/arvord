using App.Sdk;

namespace App.Processes.CompanyCard
{
    /// <summary>
    /// The "Company" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class CompanyCardFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Code" (Text).</summary>
        [Field("a1affeaa-955e-4690-92ca-41c9dd69aa18")]
        public string? CompanyCode { get; set; }

        /// <summary>"Name" (Text).</summary>
        [Field("3dce6d04-4eb9-486c-9c2f-d6100cf1ff0d")]
        public string? CompanyName { get; set; }

        /// <summary>"Owner" (Reference).</summary>
        [Field("cbc07b69-532c-4a00-b033-60c1b270eb42")]
        public Reference? Owner { get; set; }
        /// <summary>"Owner": the chosen record's key (its table's PK).</summary>
        public Guid? OwnerId => Owner?.Id;

        /// <summary>"Phone" (Text).</summary>
        [Field("b4d3df42-f27a-4f01-b1e5-e0423c8485d1")]
        public string? Phone { get; set; }

        /// <summary>"E-mail" (Text).</summary>
        [Field("ac839aeb-8906-4b42-bc65-16af98f620ca")]
        public string? Email { get; set; }

        /// <summary>"Customer" (Bool).</summary>
        [Field("8570bd17-0f2e-4c76-bc03-358f2a7a21b9")]
        public bool? Customer { get; set; }

        /// <summary>"Supplier" (Bool).</summary>
        [Field("219f879f-5933-4d02-bf44-19aaad00d3ba")]
        public bool? Supplier { get; set; }

        /// <summary>"Our company" (Bool).</summary>
        [Field("a5435f7b-f7dd-4bd6-b683-4388e0295133")]
        public bool? OwnCompany { get; set; }

        /// <summary>"Contacts" (Table): one ContactsRow per row.</summary>
        [Field("ffbe28ac-b546-40ea-bd82-e240027104ce")]
        public List<ContactsRow>? Contacts { get; set; }

        /// <summary>A row of "Contacts".</summary>
        public sealed class ContactsRow
        {
            /// <summary>"Name" (Text).</summary>
            [Field("10b2a80e-1086-4f17-8993-dc09c27f6267")]
            public string? Name { get; set; }

            /// <summary>"Title" (Text).</summary>
            [Field("702a8d1d-9e47-4c7d-9509-abd2dfc3105c")]
            public string? Title { get; set; }

            /// <summary>"E-mail" (Text).</summary>
            [Field("baf63cac-e14c-4939-94d5-220c3c0608d9")]
            public string? Email { get; set; }

            /// <summary>"Phone" (Text).</summary>
            [Field("9dd8ce5f-18b9-401c-a4ab-94ae8b7affbf")]
            public string? Phone { get; set; }

            /// <summary>"Main contact" (Bool).</summary>
            [Field("9072efef-8bf5-4525-ba16-3b294bfefd07")]
            public bool? IsMain { get; set; }

            /// <summary>"Left" (Bool).</summary>
            [Field("63624415-45e2-449d-a960-f1e522a2e39a")]
            public bool? HasLeft { get; set; }
        }

        /// <summary>"Addresses" (Table): one AddressesRow per row.</summary>
        [Field("eaaa13bb-a533-4ec7-bf34-8c0b507cfd37")]
        public List<AddressesRow>? Addresses { get; set; }

        /// <summary>A row of "Addresses".</summary>
        public sealed class AddressesRow
        {
            /// <summary>"Kind" (Text).</summary>
            [Field("d1dc3091-f10e-446f-ab8b-dda1e1223829")]
            public string? Kind { get; set; }

            /// <summary>"Street" (Text).</summary>
            [Field("560ec854-55d6-42f9-ad5b-8e8019b903b2")]
            public string? Street { get; set; }

            /// <summary>"City" (Text).</summary>
            [Field("78584e31-ea39-464f-adaf-4db3845c7449")]
            public string? City { get; set; }

            /// <summary>"Postcode" (Text).</summary>
            [Field("2002d323-8831-4cf9-9de5-b3a7ee068ed7")]
            public string? PostalCode { get; set; }

            /// <summary>"Region" (Text).</summary>
            [Field("922b88cd-3025-4072-9cbf-49714c77c44e")]
            public string? Region { get; set; }

            /// <summary>"Country" (Text).</summary>
            [Field("60dc9c33-4a0a-4585-ad93-ea0159de9aa3")]
            public string? Country { get; set; }
        }

        /// <summary>"Payment term (days)" (Number).</summary>
        [Field("ffcf187d-9a32-4612-839d-03f7529b6f4a")]
        public long? PaymentDays { get; set; }

        /// <summary>"Price list" (Reference).</summary>
        [Field("5dd7f145-d2c0-40c2-8835-4d0c0424576f")]
        public Reference? PriceList { get; set; }
        /// <summary>"Price list": the chosen record's key (its table's PK).</summary>
        public Guid? PriceListId => PriceList?.Id;

        /// <summary>"Tax number" (Text).</summary>
        [Field("1bbcd760-5781-4dad-af42-70681ae61f72")]
        public string? TaxNumber { get; set; }

        /// <summary>"Tax office" (Text).</summary>
        [Field("1072e37a-fcaf-4ff7-8b6a-6cec609ee520")]
        public string? TaxOffice { get; set; }

        /// <summary>"Website" (Text).</summary>
        [Field("0bf181c1-f9ea-4080-9f76-d1a23bf811e5")]
        public string? Website { get; set; }

        /// <summary>"Parent company" (Reference).</summary>
        [Field("3fbf5a2c-e4a2-4fd6-a48c-01b3207d6110")]
        public Reference? ParentCompany { get; set; }
        /// <summary>"Parent company": the chosen record's key (its table's PK).</summary>
        public Guid? ParentCompanyId => ParentCompany?.Id;

        /// <summary>"Remove from use" (Bool).</summary>
        [Field("6b427f89-84f9-46a3-96bd-b5a9baef2c77")]
        public bool? RemoveFromUse { get; set; }

        /// <summary>"Opened company" (Text).</summary>
        [Field("c2f0118c-4241-4646-bcd2-06135a2f2fe9")]
        public string? OpenedCompany { get; set; }
        // bpm:form-fields end
    }
}
