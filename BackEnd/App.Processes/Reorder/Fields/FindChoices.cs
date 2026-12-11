using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Reorder
{
    public sealed partial class ReorderProcess
    {
        // The Warehouse choice that shows every warehouse.
        private const string AllWarehouses = "All warehouses";

        /// <summary>Opens on every warehouse.</summary>
        [Defaults]
        public void StartEverywhere(PageRequest<ReorderFormData> request) => request.Form.Warehouse = AllWarehouses;

        /// <summary>"Warehouse": all of them, or one of the warehouses in use by its name.</summary>
        [Lookup("6828afa8-4f0c-486d-b8ec-3fd6786edc90")] // the field's Id (TemplateWorkflowFields.Id): "Warehouse"
        public IEnumerable<LookupItem<ReorderFormData>> WarehouseChoices(LookupRequest<ReorderFormData> request) =>
            new[] { new LookupItem<ReorderFormData>(AllWarehouses, AllWarehouses) }
                .Concat(WarehouseStock.InUse(request.Context.Data).Select(w => new LookupItem<ReorderFormData>(w.Name, w.Name, w.TypeName)));

        /// <summary>"Supplier": the active suppliers with this code or name; the list keeps the items it would order from them.</summary>
        [Lookup("5d152006-0b57-4adc-8cf8-e944d0f1ab2f")] // the field's Id (TemplateWorkflowFields.Id): "Supplier"
        public IEnumerable<LookupItem<ReorderFormData>> SupplierChoices(LookupRequest<ReorderFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsSupplier && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(20)
                .ToList()
                .Select(c => new LookupItem<ReorderFormData>(new Reference(c.Id, c.Name), c.Name, c.Code));
        }
    }
}
