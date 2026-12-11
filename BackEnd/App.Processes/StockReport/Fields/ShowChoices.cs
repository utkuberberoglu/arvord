using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.StockReport
{
    public sealed partial class StockReportProcess
    {
        /// <summary>Opens showing every item, its warehouses together.</summary>
        [Defaults]
        public void ShowAll(PageRequest<StockReportFormData> request)
        {
            request.Form.Show ??= StockRules.ShowChoices[0];
            request.Form.Warehouse ??= StockRules.AllWarehouses;
        }

        /// <summary>"Show": All items, For sale, Not for sale, Low or short.</summary>
        [Lookup("ce621c92-b554-5b02-97d5-217514280811")] // the field's Id (TemplateWorkflowFields.Id): "Show"
        public IEnumerable<LookupItem<StockReportFormData>> ShowChoices(LookupRequest<StockReportFormData> request) =>
            StockRules.ShowChoices.Select(s => new LookupItem<StockReportFormData>(s, s)).ToList();

        /// <summary>"Warehouse": every warehouse together, or one of the warehouses in use (every number becomes that warehouse's).</summary>
        [Lookup("eef86656-9cfd-4fc8-a4eb-1ce9cbdb56bf")] // the field's Id: "Warehouse"
        public IEnumerable<LookupItem<StockReportFormData>> WarehouseChoices(LookupRequest<StockReportFormData> request)
        {
            var q = request.Query.Trim();
            return new[] { new LookupItem<StockReportFormData>(StockRules.AllWarehouses, StockRules.AllWarehouses) }
                .Concat(WarehouseStock.InUse(request.Context.Data)
                    .Where(w => q == "" || w.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .Select(w => new LookupItem<StockReportFormData>(w.Name, w.Name, w.IsDefault ? w.TypeName + " · default" : w.TypeName)))
                .ToList();
        }
    }
}
