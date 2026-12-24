using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A production log (user decision 2026-10-26, Migrations/0021): who made how many of a production's item, from when to
    /// when - one row a run, started and finished by <see cref="ProductionLogBook"/>. EndedAt null: still running (what is
    /// being made now). Quantity: how many came out good, ScrapQuantity: how many were scrap (both in the item's unit, 0 while
    /// running). StandardSeconds: the target for one of the item that day - the recipe's (ItemRecipe.StandardSeconds) when
    /// the run started; kept on the row so a later change of the recipe does not change past performance (null: the recipe
    /// had none). Not stored, worked out: the time (EndedAt - StartedAt), the performance ((Quantity + ScrapQuantity) x
    /// StandardSeconds / time - by item, production, person or day as totals, never an average of percentages), the quality
    /// (Quantity / (Quantity + ScrapQuantity)), how many were made (the logs' totals). Stops are inside the time for now.
    /// The stock is still made in one go at the production's Done.
    /// </summary>
    [DataModel("3c454ccd-f8b6-4e66-8e34-af6315b7c8c0")]
    public sealed class ProductionLog
    {
        public Guid Id { get; set; }
        [References(typeof(ProductionItem))] public Guid ProductionItemId { get; set; }
        [References(typeof(User))] public Guid UserId { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
        [Precision(19, 6)] public decimal ScrapQuantity { get; set; }
        [Precision(19, 6)] public decimal? StandardSeconds { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
