using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A note on a supplier's price (until 2026-10-26 PurchaseQuoteNote, same model GUID, Migrations/0027); a price has any
    /// number (the Quote process writes the first, the Quote note process the others). Who wrote it and when is the step that
    /// wrote it (WorkflowStepId). Never changed: a wrong note is corrected by a new one.
    /// </summary>
    [DataModel("d9f861b0-209b-4da9-8462-32522d8f85ea")]
    public sealed class SupplierPriceNote
    {
        public Guid Id { get; set; }
        [References(typeof(SupplierPrice))] public Guid SupplierPriceId { get; set; }
        [MaxLength(2000)] public string Text { get; set; } = "";
        [References(typeof(WorkflowStep))] public Guid WorkflowStepId { get; set; }
    }
}
