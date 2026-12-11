using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A line of a recipe (<see cref="ItemRecipe"/>): Quantity of Component goes into one piece of the recipe's item
    /// ("resistor x 400" is one line). The item made is the recipe's, not repeated here (user decision 2026-10-23; until
    /// then this was ItemComponent with a ParentItemId - same model GUID, the table renamed in Migrations/0016). A component
    /// may be in many recipes; no item is inside itself through any of its recipes, at any depth (<see cref="StockBook"/>
    /// refuses a loop). A production does not point here: what it was sent is its own list (<see cref="ProductionItemPart"/>).
    /// ScrapPercent: the part's own waste in this recipe (cutting a cable, 5% of it is lost); empty when not given (user
    /// decision 2026-10-23, Migrations/0018). Nothing reads it yet: what a production needs with it is worked out, not stored.
    /// </summary>
    [DataModel("d51d5da4-0c3c-4f61-be3d-9436fc41028b"), Unique(nameof(ItemRecipeId), nameof(ComponentItemId))]
    public sealed class ItemRecipeLine
    {
        public Guid Id { get; set; }
        [References(typeof(ItemRecipe))] public Guid ItemRecipeId { get; set; }
        [References(typeof(Item))] public Guid ComponentItemId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        [Precision(5, 2)] public decimal? ScrapPercent { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
