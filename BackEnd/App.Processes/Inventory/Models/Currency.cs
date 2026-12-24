using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A currency (user decision 2026-10-26, Migrations/0026): Code is its ISO 4217 code (USD, EUR, TRY, CNY...), unique;
    /// Decimals how many decimals an amount in it shows; exactly one is the default (IsDefault) - USD at first - used when a
    /// document gives none. Purchases, sales, supplier prices, price lists and opportunities point to theirs (CurrencyId)
    /// instead of carrying a code. No exchange rates yet: they come when amounts in several currencies are added up.
    /// </summary>
    [DataModel("72b1dc7a-587d-406f-ac81-3b0d9f1fb385"), Unique(nameof(Code))]
    public sealed class Currency
    {
        public Guid Id { get; set; }
        [MaxLength(3)] public string Code { get; set; } = "";
        [MaxLength(100)] public string Name { get; set; } = "";
        [MaxLength(10)] public string? Symbol { get; set; }
        public int Decimals { get; set; }
        public bool IsDefault { get; set; }
        /// <summary>Soft delete: removed from use (kept for the documents in it).</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
