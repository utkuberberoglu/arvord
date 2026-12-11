using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// How many of a lot (or which serial) a delivery took (user decision 2026-10-23): the step that delivered it is a Sale's,
    /// so the customer is read from there (the step's process, its CompanyId), not stored. Choosing the lot is not required -
    /// a delivery without a lot chosen has no row here. Written once.
    /// </summary>
    [DataModel("d9e0b76f-d531-4721-994b-6c19830a0a45"), Unique(nameof(WorkflowStepId), nameof(ItemLotId))]
    public sealed class ItemLotDelivery
    {
        public Guid Id { get; set; }
        [References(typeof(ItemLot))] public Guid ItemLotId { get; set; }
        [References(typeof(WorkflowStep))] public Guid WorkflowStepId { get; set; }
        [Precision(19, 6)] public decimal Quantity { get; set; }
    }
}
