using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// How many of a purchase line one receiving step took in (user decision 2026-10-26, Migrations/0024), in the item's unit:
    /// who and when are the step's own record. A line once per step. How much of an order has come is their total, worked
    /// out; what is left to come is the line's quantity less it. Written when goods are received (the Purchase process).
    /// Receipts before 2026-10-26 are only in their steps' forms.
    /// </summary>
    [DataModel("82df39d1-ea0b-4eb9-864a-e037e7348820"), Unique(nameof(PurchaseLineId), nameof(WorkflowStepId))]
    public sealed class PurchaseReceipt
    {
        public Guid Id { get; set; }
        [References(typeof(PurchaseLine))] public Guid PurchaseLineId { get; set; }
        [References(typeof(WorkflowStep))] public Guid WorkflowStepId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
    }
}
