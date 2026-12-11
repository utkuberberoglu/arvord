using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A thing kept in the warehouse - bought, made or both; no raw / semi-finished / finished split. IsForSale: it
    /// can be sold. The code is unique among the items not deleted (Migrations/0001). Its numbers are in <see cref="Stock"/>
    /// (a row per warehouse it is in), the ways it is made in <see cref="ItemRecipe"/>, its lots and serials in <see cref="ItemLot"/>.
    /// </summary>
    [DataModel("cec7a401-d217-4b61-8348-20815f8b59c6")]
    public sealed class Item
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Code { get; set; } = "";
        [MaxLength(200)] public string Name { get; set; } = "";
        /// <summary>How it is counted (pcs, kg, m...); every quantity of it is in this unit. A text column until Migrations/0017.</summary>
        [References(typeof(UnitOfMeasure))] public Guid UnitOfMeasureId { get; set; }
        public bool IsForSale { get; set; }
        /// <summary>Who makes it (null: not given). With Model: one brand and model is one card (Migrations/0019).</summary>
        [References(typeof(Brand))] public Guid? BrandId { get; set; }
        /// <summary>The maker's model or part number.</summary>
        [MaxLength(100)] public string? Model { get; set; }
        /// <summary>How its pieces are followed: not at all, by lot, or each by a serial number of its own (whole pieces). Its lots: <see cref="ItemLot"/>.</summary>
        [DefaultValue(ItemTracking.None)] public ItemTracking Tracking { get; set; }
        /// <summary>What the numbers its lots get begin with (letters allowed); cards with the same prefix share one counter. Empty: its code and "-".</summary>
        [MaxLength(20)] public string? LotPrefix { get; set; }
        /// <summary>How many days a lot of it can be used (null: it does not expire); a lot's ExpiresOn is worked out from it when the lot is born.</summary>
        public int? ShelfLifeDays { get; set; }
        /// <summary>How many months it is under warranty from its delivery (null: none); a repair's warranty is worked out from it.</summary>
        public int? WarrantyMonths { get; set; }
        /// <summary>Its tax rate (null: not given); the rate itself is kept once, in <see cref="TaxRate"/>.</summary>
        [References(typeof(TaxRate))] public Guid? TaxRateId { get; set; }
        /// <summary>The weight of one of it, in kilograms (null: not given).</summary>
        [Precision(19, 6)] public decimal? WeightKg { get; set; }
        /// <summary>The size of one of it, in millimetres (null: not given).</summary>
        [Precision(19, 6)] public decimal? LengthMm { get; set; }
        [Precision(19, 6)] public decimal? WidthMm { get; set; }
        [Precision(19, 6)] public decimal? HeightMm { get; set; }
        /// <summary>Soft delete: removed from use (kept for its history); its code is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>How an item's pieces are followed (<see cref="Item.Tracking"/>): None, by Lot, or Serial - each piece a lot of one.</summary>
    public enum ItemTracking { None, Lot, Serial }
}
