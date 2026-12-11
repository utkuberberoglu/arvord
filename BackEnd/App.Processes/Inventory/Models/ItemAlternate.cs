using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An item's alternates, an item to itself many-to-many (user decision 2026-10-16): Alternate can be used instead of Item.
    /// IsTwoWay (the default): each can be used instead of the other; false: only Alternate instead of Item, not back. One row
    /// per pair: (B, A) is not added when (A, B) is there - the code that writes keeps it (a check cannot see other rows); the
    /// database refuses an item as its own alternate (Migrations/0014). Rows are not passed on: A-B and B-C do not make A-C,
    /// that is a row of its own. An item removed from use keeps its rows (it is soft deleted); lists of alternates skip it.
    /// </summary>
    [DataModel("9997eb1a-fcd1-4bff-8335-0b71ff8d1879"), Unique(nameof(ItemId), nameof(AlternateItemId))]
    public sealed class ItemAlternate
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(Item))] public Guid AlternateItemId { get; set; }
        /// <summary>Each can be used instead of the other (the default); false: only AlternateItemId instead of ItemId.</summary>
        [DefaultValue(true)] public bool IsTwoWay { get; set; } = true;
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
