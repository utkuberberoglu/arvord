using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An item a production makes and how many: production ↔ item, many to many (several items in one production). It is made
    /// in one go (StockBook.Produce) or not at all (StockBook.Cancel). ItemRecipeId: the recipe it was sent with (an item may
    /// have several); what it was sent is its list (<see cref="ProductionItemPart"/>). How many were made, when and by whom,
    /// and how fast are its logs (<see cref="ProductionLog"/>); its Ready and InProcess columns went in Migrations/0021 (the
    /// logs' totals and the open log say them).
    /// </summary>
    [DataModel("c4e81f27-9b35-4a6d-8e12-5f7a0d3b9c66"), Unique(nameof(ProductionId), nameof(ItemId))]
    public sealed class ProductionItem
    {
        public Guid Id { get; set; }
        [References(typeof(Production))] public Guid ProductionId { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(ItemRecipe))] public Guid ItemRecipeId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
