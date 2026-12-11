using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A way of making an item (user decision 2026-10-23): its lines are <see cref="ItemRecipeLine"/>. An item may have
    /// several (an automatic line, a hand-made one...); exactly one is its default - what a production is sent with unless
    /// another is chosen, and what a part's own parts are read from. The name is unique among the item's recipes not
    /// deleted (Migrations/0001, 0016). A recipe can change freely: a production keeps what it was sent
    /// (<see cref="ProductionItemPart"/>).
    /// LossPercent: the process loss of this way of making - of what is started, this share does not come out good (100
    /// started, 97 out: 3). StandardSeconds: the cycle time - how long one of the item (one of its unit) takes this way;
    /// what a production's performance is measured against. Both empty when not given (user decision 2026-10-23,
    /// Migrations/0018); nothing reads them yet.
    /// </summary>
    [DataModel("5c0a6a90-6eb7-4c9e-8b8c-471c58e0d750")]
    public sealed class ItemRecipe
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        public bool IsDefault { get; set; }
        [Precision(5, 2)] public decimal? LossPercent { get; set; }
        [Precision(19, 6)] public decimal? StandardSeconds { get; set; }
        /// <summary>Soft delete: removed from use (the productions sent with it keep pointing to it); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
