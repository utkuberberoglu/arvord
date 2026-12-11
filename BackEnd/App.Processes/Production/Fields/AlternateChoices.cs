using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// "Alternates chosen" - Part: the parts of this order that have an alternate to choose, by code (each with its name and,
        /// when it is short, its state), whose code or name holds what is typed.
        /// </summary>
        [Lookup("f8d04e67-0e2c-4577-b866-646e068a9b0b")] // the column's Id (TemplateWorkflowFields.Id): "Alternates chosen" - "Part"
        public IEnumerable<LookupItem<ProductionFormData>> AlternatePartChoices(LookupRequest<ProductionFormData> request)
        {
            var q = request.Query.Trim();
            return OrderCheck.Of(request.Context, request.Form).Parts
                .Where(p => p.Alternates.Count > 0 && (q == "" || Holds(p.Part, q)))
                .Select(p => new LookupItem<ProductionFormData>(p.Part.Code, p.Part.Code, p.State is { } state ? $"{p.Part.Name} · {state}" : p.Part.Name))
                .ToList();
        }

        /// <summary>
        /// "Alternates chosen" - Use instead: what may go instead of the order's parts (StockBook.AlternatesOf, in the part's unit,
        /// not a part of the order itself), whose code or name holds what is typed - each with its name, the part it goes
        /// instead of and how many of it are Ready. Choosing one fills the row's Part with that part, so one choice is enough.
        /// </summary>
        [Lookup("f4854c34-a623-46a8-8cfc-a2438ac47805")] // the column's Id (TemplateWorkflowFields.Id): "Alternates chosen" - "Use instead"
        public IEnumerable<LookupItem<ProductionFormData>> UseInsteadChoices(LookupRequest<ProductionFormData> request)
        {
            var q = request.Query.Trim();
            var context = request.Context;
            var parts = OrderCheck.Of(context, request.Form).Parts.Where(p => p.Alternates.Count > 0).ToList();
            var ids = parts.SelectMany(p => p.Alternates).Select(a => a.Id).Distinct().ToList();
            if (ids.Count == 0)
                return [];
            // Ready where the order takes its parts: the default warehouse (StockBook's).
            var place = new StockBook(context).WarehouseId;
            var ready = context.Data.Query<Stock>().Where(s => s.WarehouseId == place && ids.Contains(s.ItemId)).ToList()
                .ToDictionary(s => s.ItemId, s => s.Ready);
            return parts
                .SelectMany(p => p.Alternates.Where(a => q == "" || Holds(a, q)).Select(a => (Part: p, Alternate: a)))
                .Select(c => new LookupItem<ProductionFormData>(c.Alternate.Code, c.Alternate.Code,
                        $"{c.Alternate.Name} · instead of {c.Part.Part.Code} · {ItemLines.Text(ready.GetValueOrDefault(c.Alternate.Id), c.Part.Unit)} ready")
                    .FillColumn<ProductionFormData.InsteadRow>(r => r.Part, c.Part.Part.Code))
                .ToList();
        }

        // An item whose code or name holds what is typed (case does not matter).
        private static bool Holds(Item item, string typed) =>
            item.Code.Contains(typed, StringComparison.OrdinalIgnoreCase) || item.Name.Contains(typed, StringComparison.OrdinalIgnoreCase);
    }
}
