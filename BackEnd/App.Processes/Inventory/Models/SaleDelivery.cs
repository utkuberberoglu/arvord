using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// How many of a sale line one delivering step sent out (user decision 2026-10-26, Migrations/0024), in the item's unit:
    /// who and when are the step's own record. A line once per step. How much of an order has gone is their total, worked
    /// out. Which lot or serial went is <see cref="ItemLotDelivery"/> (when one was chosen). Written when goods are delivered
    /// (the Sale process). Deliveries before 2026-10-26 are only in their steps' forms.
    /// </summary>
    [DataModel("8b3946ef-31e4-421d-b0c1-6f1a4780be6f"), Unique(nameof(SaleLineId), nameof(WorkflowStepId))]
    public sealed class SaleDelivery
    {
        public Guid Id { get; set; }
        [References(typeof(SaleLine))] public Guid SaleLineId { get; set; }
        [References(typeof(WorkflowStep))] public Guid WorkflowStepId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
    }
}
