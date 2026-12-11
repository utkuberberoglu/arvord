using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Quote
{
    public sealed partial class QuoteProcess
    {
        /// <summary>A new price list opens in the default currency.</summary>
        [Defaults]
        public void StartInDefaultCurrency(PageRequest<QuoteFormData> request)
        {
            if (string.IsNullOrWhiteSpace(request.Form.Currency))
                request.Form.Currency = Currencies.ByCode(request.Context.Data, null)?.Code;
        }

        /// <summary>Each price row's item name and unit (the quantity it is for is in that unit), worked out from its code.</summary>
        [FieldStates]
        public void WorkedOut(PageRequest<QuoteFormData> request)
        {
            request.ComputedColumn<QuoteFormData.LinesRow>(r => r.ItemName);
            request.ComputedColumn<QuoteFormData.LinesRow>(r => r.Unit);
            var rows = request.Form.Lines;
            if (rows is null || rows.Count == 0)
                return;
            var data = request.Context.Data;
            var items = ItemLines.ByCode(data, rows.Select(r => r.ItemCode));
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            foreach (var row in rows)
            {
                var found = row.ItemCode?.Trim() is { Length: > 0 } code && items.TryGetValue(code, out var item) ? item : null;
                row.ItemName = found?.Name;
                row.Unit = found is null ? null : units.GetValueOrDefault(found.UnitOfMeasureId)?.Code;
            }
        }

        /// <summary>"Supplier": the active suppliers with this code or name.</summary>
        [Lookup("87776722-9120-5405-b930-e47ddaf769de")] // the field's Id (TemplateWorkflowFields.Id): "Supplier"
        public IEnumerable<LookupItem<QuoteFormData>> SupplierChoices(LookupRequest<QuoteFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsSupplier && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(20)
                .ToList()
                .Select(c => new LookupItem<QuoteFormData>(new Reference(c.Id, c.Name), c.Name, c.Code));
        }

        /// <summary>"Currency": the currencies in use whose code or name holds what is typed.</summary>
        [Lookup("20229f01-f221-5c37-8e73-beab65f94960")] // the field's Id (TemplateWorkflowFields.Id): "Currency"
        public IEnumerable<LookupItem<QuoteFormData>> CurrencyChoices(LookupRequest<QuoteFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Currency>()
                .Where(c => !c.IsDeleted && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Code)
                .ToList()
                .Select(c => new LookupItem<QuoteFormData>(c.Code, c.Code, c.Name));
        }

        /// <summary>"Prices" -> "Item": a row's item by code or name (the package's one item choice).</summary>
        [Lookup("7061804c-9a86-53fd-946c-f3b357f029fe")] // the column's Id (TemplateWorkflowFields.Id): "Prices" -> "Item"
        public IEnumerable<LookupItem<QuoteFormData>> LineItems(LookupRequest<QuoteFormData> request) =>
            ItemChoices.For(request, new ItemColumns<QuoteFormData.LinesRow>());
    }
}
