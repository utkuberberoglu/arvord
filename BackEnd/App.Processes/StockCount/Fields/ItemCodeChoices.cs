using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.StockCount
{
    public sealed partial class StockCountProcess
    {
        /// <summary>"Lines" -> "Item": an item in use, by code or name (the package's one item choice); its name, unit and book follow.</summary>
        [Lookup("f74d705b-0d21-416a-972a-2952b45de2ee")] // the column's Id (TemplateWorkflowFields.Id): "Lines" -> "Item"
        public IEnumerable<LookupItem<StockCountFormData>> LineItemChoices(LookupRequest<StockCountFormData> request) =>
            ItemChoices.For(request, new ItemColumns<StockCountFormData.LinesRow>());

        /// <summary>
        /// "Warehouse": the warehouses in use, the default first. Choosing one fills the sheet with every item kept there - each
        /// item with a shelf row in it, by code (EXPERIENCE.md "Count": the sheet starts with every item kept there); its name,
        /// unit and book are worked out ([FieldStates]). From a Warehouses row the warehouse comes filled, so the sheet does.
        /// </summary>
        [Lookup("e45288c7-9116-42fb-accd-43eaf072e533")] // the field's Id (TemplateWorkflowFields.Id): "Warehouse"
        public IEnumerable<LookupItem<StockCountFormData>> WarehouseChoices(LookupRequest<StockCountFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var places = WarehouseStock.InUse(data).Where(w => q == "" || w.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(ItemChoices.Listed).ToList();
            var ids = places.Select(w => w.Id).ToList();
            var kept = (from s in data.Query<Stock>()
                        where ids.Contains(s.WarehouseId)
                        join i in data.Query<Item>() on s.ItemId equals i.Id
                        where !i.IsDeleted
                        orderby i.Code
                        select new { s.WarehouseId, i.Code })
                .ToList()
                .ToLookup(s => s.WarehouseId, s => s.Code);
            return places.Select(w => new LookupItem<StockCountFormData>(new Reference(w.Id, w.Name), w.Name, w.IsDefault ? w.TypeName + " · default" : w.TypeName)
                    .Fill(f => f.Lines, kept[w.Id].Select(code => new StockCountFormData.LinesRow { ItemCode = code }).ToList()))
                .ToList();
        }
    }
}
