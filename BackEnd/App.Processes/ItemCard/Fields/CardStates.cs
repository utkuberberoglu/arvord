using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ItemCard
{
    public sealed partial class ItemCardProcess
    {
        /// <summary>A new item is followed by no lot or serial until told otherwise.</summary>
        [Defaults]
        public void NewItem(PageRequest<ItemCardFormData> request) => request.Form.Tracking ??= nameof(ItemTracking.None);

        /// <summary>
        /// The columns the code works out as the card is typed (EXPERIENCE.md "Lines": worked-out cells are tint): a reorder
        /// level's Ready now in its warehouse, a price list's currency, an alternate's and a supplier's name, a recipe part's
        /// name, unit and what one piece needs of it with its scrap (StockBook.PartQuantity for one piece, rounded up to the
        /// part's unit). What is typed into them is ignored.
        /// </summary>
        [FieldStates]
        public void CardStates(PageRequest<ItemCardFormData> request)
        {
            request.ComputedColumn<ItemCardFormData.ReorderLevelsRow>(r => r.ReadyNow);
            request.ComputedColumn<ItemCardFormData.PricesRow>(r => r.Currency);
            request.ComputedColumn<ItemCardFormData.RecipesRow>(r => r.PartName);
            request.ComputedColumn<ItemCardFormData.RecipesRow>(r => r.PartUnit);
            request.ComputedColumn<ItemCardFormData.RecipesRow>(r => r.NeededPerPiece);
            request.ComputedColumn<ItemCardFormData.AlternatesRow>(r => r.ItemName);
            request.ComputedColumn<ItemCardFormData.SuppliersRow>(r => r.SupplierName);
            WorkOut(request.Context, request.Form);
        }

        // Sets the worked-out cells on the form's rows (each table read only when it has rows).
        private static void WorkOut(IFlowContext context, ItemCardFormData form)
        {
            var data = context.Data;
            var stock = new StockBook(context);

            if (form.ReorderLevels is { Count: > 0 } levels)
            {
                var item = stock.ItemByCode(form.ItemCode);
                var unit = item is null ? null : stock.UnitOf(item);
                var ready = item is null ? new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                    : (WarehouseStock.ReadyByWarehouse(data, [item.Id]).GetValueOrDefault(item.Id) ?? [])
                        .GroupBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(g => g.Key, g => g.Sum(w => w.Ready), StringComparer.OrdinalIgnoreCase);
                var places = WarehouseStock.InUse(data).Select(w => w.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var row in levels)
                {
                    var name = row.Warehouse?.Trim() ?? "";
                    row.ReadyNow = unit is not null && places.Contains(name) ? ItemLines.InUnit(ready.GetValueOrDefault(name), unit) : null;
                }
            }

            if (form.Prices is { Count: > 0 } prices)
            {
                var currencies = Currencies.All(data);
                var lists = PriceListUse.InUse(data)
                    .GroupBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().CurrencyId, StringComparer.OrdinalIgnoreCase);
                foreach (var row in prices)
                    row.Currency = lists.TryGetValue(row.PriceList?.Trim() ?? "", out var currency) ? currencies.GetValueOrDefault(currency)?.Code : null;
            }

            var codes = (form.Recipes ?? []).Select(r => r.PartCode).Concat((form.Alternates ?? []).Select(a => a.ItemCode))
                .Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (codes.Count > 0)
            {
                var items = data.Query<Item>().Where(i => !i.IsDeleted && codes.Contains(i.Code)).ToList()
                    .GroupBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                foreach (var row in form.Recipes ?? [])
                {
                    var part = items.GetValueOrDefault(row.PartCode?.Trim() ?? "");
                    var unit = part is null ? null : stock.UnitOf(part);
                    row.PartName = part?.Name;
                    row.PartUnit = unit?.Code;
                    row.NeededPerPiece = unit is not null && row.PerPiece is decimal per && per > 0 && per <= ItemLines.MaxQuantity
                        && row.ScrapPercent is not (< 0 or >= 100)
                        ? StockBook.PartQuantity(1, per, row.ScrapPercent, null, unit.Decimals)
                        : null;
                }
                foreach (var row in form.Alternates ?? [])
                    row.ItemName = items.GetValueOrDefault(row.ItemCode?.Trim() ?? "")?.Name;
            }

            if (form.Suppliers is { Count: > 0 } suppliers)
            {
                var wanted = suppliers.Select(s => s.CompanyCode?.Trim()).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
                var names = data.Query<Company>().Where(c => !c.IsDeleted && c.IsSupplier && wanted.Contains(c.Code)).ToList()
                    .GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);
                foreach (var row in suppliers)
                    row.SupplierName = names.GetValueOrDefault(row.CompanyCode?.Trim() ?? "");
            }
        }
    }
}
