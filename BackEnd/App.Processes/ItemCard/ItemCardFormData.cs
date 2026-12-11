using App.Sdk;

namespace App.Processes.ItemCard
{
    /// <summary>
    /// The "Item" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class ItemCardFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Code" (Text).</summary>
        [Field("8c545e4a-50f0-56a8-a190-791f15f5987c")]
        public string? ItemCode { get; set; }

        /// <summary>"Name" (Text).</summary>
        [Field("d84a659d-ef11-5b2b-88b1-f2473378e9cc")]
        public string? ItemName { get; set; }

        /// <summary>"Unit" (Text).</summary>
        [Field("befca942-6227-5f76-a19d-1f9b0fe7033a")]
        public string? Unit { get; set; }

        /// <summary>"For sale" (Bool).</summary>
        [Field("5f342a6c-9c57-5488-ae84-3a35bee2ced8")]
        public bool? ForSale { get; set; }

        /// <summary>"Picture" (Files).</summary>
        [Field("e2110fa8-9922-53af-9e23-179348931da4")]
        public List<FileRef>? Images { get; set; }

        /// <summary>"Tracking" (Text).</summary>
        [Field("6c6107a5-4bfd-4c1a-a0e1-102abf64cba1")]
        public string? Tracking { get; set; }

        /// <summary>"Lot prefix" (Text).</summary>
        [Field("572d000d-8b24-4fff-ab4d-8ea13d7e8104")]
        public string? LotPrefix { get; set; }

        /// <summary>"Shelf life (days)" (Number).</summary>
        [Field("78d2e843-079c-4439-80bf-e97e83bd1152")]
        public long? ShelfLifeDays { get; set; }

        /// <summary>"Reorder levels" (Table): one ReorderLevelsRow per row.</summary>
        [Field("0de20f4d-4fa8-40d2-9551-fbafc8bd6b8b")]
        public List<ReorderLevelsRow>? ReorderLevels { get; set; }

        /// <summary>A row of "Reorder levels".</summary>
        public sealed class ReorderLevelsRow
        {
            /// <summary>"Warehouse" (Text).</summary>
            [Field("dad7428e-1239-4db3-83db-9a4dc09e653b")]
            public string? Warehouse { get; set; }

            /// <summary>"Reorder level" (Decimal).</summary>
            [Field("a9f91025-f5ed-4a0d-bd16-c7fbfd4e1c9c")]
            public decimal? ReorderLevel { get; set; }

            /// <summary>"Reorder quantity" (Decimal).</summary>
            [Field("01423558-323c-4f34-a077-d2ef847a6c78")]
            public decimal? ReorderQuantity { get; set; }

            /// <summary>"Ready now" (Decimal).</summary>
            [Field("a5de5b5b-348f-478d-b5b8-1821637c3a6f")]
            public decimal? ReadyNow { get; set; }
        }

        /// <summary>"Barcodes" (Table): one BarcodesRow per row.</summary>
        [Field("b8e203f1-3d84-4a25-ba1a-0d7669d1d376")]
        public List<BarcodesRow>? Barcodes { get; set; }

        /// <summary>A row of "Barcodes".</summary>
        public sealed class BarcodesRow
        {
            /// <summary>"Barcode" (Text).</summary>
            [Field("725fb5d0-ccf0-458f-a65c-4cdaac45aad7")]
            public string? Barcode { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("bdbb8e6d-fd94-4280-9812-249cef7f7e41")]
            public string? Unit { get; set; }
        }

        /// <summary>"Other units" (Table): one OtherUnitsRow per row.</summary>
        [Field("bef67428-30cb-4e5b-aaf2-20622c3e1021")]
        public List<OtherUnitsRow>? OtherUnits { get; set; }

        /// <summary>A row of "Other units".</summary>
        public sealed class OtherUnitsRow
        {
            /// <summary>"Unit" (Text).</summary>
            [Field("09f75302-d330-4c40-81c6-20ecfaa05628")]
            public string? Unit { get; set; }

            /// <summary>"Of the item's unit" (Decimal).</summary>
            [Field("8939a4ea-bc82-4026-92fc-d9b6260201f8")]
            public decimal? Factor { get; set; }
        }

        /// <summary>"Tax" (Reference).</summary>
        [Field("4b151c62-410c-4adc-8796-52d953c51bb7")]
        public Reference? TaxRate { get; set; }
        /// <summary>"Tax": the chosen record's key (its table's PK).</summary>
        public Guid? TaxRateId => TaxRate?.Id;

        /// <summary>"Sale prices" (Table): one PricesRow per row.</summary>
        [Field("b51d7a8e-eead-425e-a8e3-ca680c2d6b31")]
        public List<PricesRow>? Prices { get; set; }

        /// <summary>A row of "Sale prices".</summary>
        public sealed class PricesRow
        {
            /// <summary>"Price list" (Text).</summary>
            [Field("1d027c98-fd21-4381-9e87-c3cbede77d94")]
            public string? PriceList { get; set; }

            /// <summary>"Currency" (Text).</summary>
            [Field("2c8fa646-ba92-4671-ac19-a0d6ceb6a82f")]
            public string? Currency { get; set; }

            /// <summary>"Unit price" (Decimal).</summary>
            [Field("4cda3259-99d9-4fd3-b819-3af5f66cb16b")]
            public decimal? UnitPrice { get; set; }
        }

        /// <summary>"Weight (kg)" (Decimal).</summary>
        [Field("6f21be0b-fae8-4cec-99af-6a9e4569dbe0")]
        public decimal? WeightKg { get; set; }

        /// <summary>"Length (mm)" (Decimal).</summary>
        [Field("2f1e8460-32ed-4e36-930c-6d0107ecdb7c")]
        public decimal? LengthMm { get; set; }

        /// <summary>"Width (mm)" (Decimal).</summary>
        [Field("3dff85ac-4ffd-4b94-8945-2288e496a630")]
        public decimal? WidthMm { get; set; }

        /// <summary>"Height (mm)" (Decimal).</summary>
        [Field("a02b5fbb-be33-40ac-a04f-e1ca5dca3420")]
        public decimal? HeightMm { get; set; }

        /// <summary>"Recipes" (Table): one RecipesRow per row.</summary>
        [Field("eadedebf-3a87-4a34-876e-d8e058f1dc5b")]
        public List<RecipesRow>? Recipes { get; set; }

        /// <summary>A row of "Recipes".</summary>
        public sealed class RecipesRow
        {
            /// <summary>"Recipe" (Text).</summary>
            [Field("51e5bdc5-c4e7-4f0b-9359-fe9e2a660c38")]
            public string? RecipeName { get; set; }

            /// <summary>"Default" (Bool).</summary>
            [Field("07b28ad0-f0d3-449d-b777-78aa84ad933c")]
            public bool? IsDefault { get; set; }

            /// <summary>"Loss %" (Decimal).</summary>
            [Field("fa73d8e0-24f9-428e-84c2-65f6888fdbd5")]
            public decimal? LossPercent { get; set; }

            /// <summary>"Time per piece (min)" (Decimal).</summary>
            [Field("f9083968-7b7c-43a7-877c-0f13cf02c493")]
            public decimal? MinutesPerPiece { get; set; }

            /// <summary>"Part" (Text).</summary>
            [Field("cfce89cf-b0d7-4b4e-8137-3c59acf02eff")]
            public string? PartCode { get; set; }

            /// <summary>"Part name" (Text).</summary>
            [Field("ea725896-1a86-4e19-baf5-fe124497a847")]
            public string? PartName { get; set; }

            /// <summary>"Unit" (Text).</summary>
            [Field("ac517ba4-caf9-4cb9-b847-447121676395")]
            public string? PartUnit { get; set; }

            /// <summary>"Per piece" (Decimal).</summary>
            [Field("f3349dee-e7e5-459d-ae77-699676646cbe")]
            public decimal? PerPiece { get; set; }

            /// <summary>"Scrap %" (Decimal).</summary>
            [Field("753a9adc-b546-48b7-9dd5-b80b7db62576")]
            public decimal? ScrapPercent { get; set; }

            /// <summary>"Needed per piece" (Decimal).</summary>
            [Field("42bd3174-0c55-4dec-a3c1-f8ce1415d253")]
            public decimal? NeededPerPiece { get; set; }
        }

        /// <summary>"Alternates" (Table): one AlternatesRow per row.</summary>
        [Field("34dda91d-efd0-400f-9494-91d9d2fa1c78")]
        public List<AlternatesRow>? Alternates { get; set; }

        /// <summary>A row of "Alternates".</summary>
        public sealed class AlternatesRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("a0a8a397-e1c7-4b30-b095-0a65307ce469")]
            public string? ItemCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("dc8c8af9-2db6-47ba-b1ab-c67664bbef9b")]
            public string? ItemName { get; set; }

            /// <summary>"Either way" (Bool).</summary>
            [Field("ad3ed034-c167-4f12-a004-7fcf06bc2f5e")]
            public bool? EitherWay { get; set; }
        }

        /// <summary>"Suppliers" (Table): one SuppliersRow per row.</summary>
        [Field("4a2a7478-5427-5c8e-87ef-2d38505cdb3b")]
        public List<SuppliersRow>? Suppliers { get; set; }

        /// <summary>A row of "Suppliers".</summary>
        public sealed class SuppliersRow
        {
            /// <summary>"Supplier" (Text).</summary>
            [Field("a37dabb8-93bd-5f59-99b1-80d9cbebd957")]
            public string? CompanyCode { get; set; }

            /// <summary>"Name" (Text).</summary>
            [Field("26d94ed0-61d0-4434-a4e0-372bb7a6ded1")]
            public string? SupplierName { get; set; }

            /// <summary>"Their item code" (Text).</summary>
            [Field("61af9351-ef90-5a64-8375-f343d5ab8f14")]
            public string? TheirCode { get; set; }

            /// <summary>"Lead time (days)" (Number).</summary>
            [Field("6ec3e673-6018-4fb7-bd4f-17b76952d646")]
            public long? LeadTimeDays { get; set; }

            /// <summary>"Minimum order" (Decimal).</summary>
            [Field("03a8bac2-9135-4678-91e7-fdc8eb7a3dc4")]
            public decimal? MinOrder { get; set; }
        }

        /// <summary>"Brand" (Text).</summary>
        [Field("af50cc73-71f6-4d1c-b3a2-dba9c328c98b")]
        public string? Brand { get; set; }

        /// <summary>"Model" (Text).</summary>
        [Field("93a5867d-74fe-4e59-9590-a2349442eda6")]
        public string? Model { get; set; }

        /// <summary>"Documents" (Files).</summary>
        [Field("9b6316ea-9443-493e-b695-5c3ea9df9098")]
        public List<FileRef>? Documents { get; set; }

        /// <summary>"Remove from use" (Bool).</summary>
        [Field("16b1241f-cd4b-5fdd-a886-f938a30f58b1")]
        public bool? RemoveFromUse { get; set; }

        /// <summary>"Opened item" (Text).</summary>
        [Field("a0b7e1b9-1b40-49e7-b296-7c5d7ec78d1e")]
        public string? OpenedItem { get; set; }
        // bpm:form-fields end
    }
}
