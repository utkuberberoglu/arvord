using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ProductionReport
{
    public sealed partial class ProductionReportProcess
    {
        /// <summary>"Item": an item by code or name (the package's one item choice); typing alone still finds the orders by it.</summary>
        [Lookup("e4c4e289-d4d7-50c0-b5ee-2baa2ab00cc8")] // the field's Id (TemplateWorkflowFields.Id): "Item"
        public IEnumerable<LookupItem<ProductionReportFormData>> ItemCodeChoices(LookupRequest<ProductionReportFormData> request) =>
            ItemChoices.For(request, new ItemColumns<ProductionReportFormData>());
    }
}
