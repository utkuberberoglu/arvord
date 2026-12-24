using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// How an item is counted (user decision 2026-10-23): pcs, kg, m, l... Every item has one (<see cref="Item.UnitOfMeasureId"/>)
    /// and every quantity of the item - stock, recipe lines, orders, quotes - is in it; no line has a unit of its own.
    /// Decimals: how many decimals a quantity of it may have (0: whole numbers only; at most 6, the quantities' columns).
    /// The code is unique among the units not deleted (Migrations/0017, which also writes the first ones).
    /// </summary>
    [DataModel("dfc6b57f-d40b-4d2c-9b31-9231d00813df")]
    public sealed class UnitOfMeasure
    {
        public Guid Id { get; set; }
        /// <summary>What people write and read next to a quantity: pcs, kg, m...</summary>
        [MaxLength(20)] public string Code { get; set; } = "";
        [MaxLength(100)] public string Name { get; set; } = "";
        public int Decimals { get; set; }
        /// <summary>Soft delete: removed from use (kept for the items that point to it); its code is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>Whether a quantity in this unit has no more decimals than it allows.</summary>
        public bool Takes(decimal quantity) => decimal.Round(quantity, Decimals) == quantity;

        /// <summary>What a quantity in it may be, for a message: "a whole number", "at most 3 decimals".</summary>
        public string Allowed() => Decimals == 0 ? "a whole number" : $"at most {Decimals} decimals";
    }
}
