using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ItemCard
{
    public sealed partial class ItemCardProcess
    {
        /// <summary>
        /// "card" on the page (read only): what the page shows beside the fields, worked out from the values typed so far - each
        /// closed section's one-line summary (EXPERIENCE.md "Closed sections"; Problem: the section holds a value Save refuses,
        /// so the page opens it and its summary says why), whether the code is an item already saved (Exists) and removed from
        /// use (Removed: the page shows "Removed from use" by its name), why it cannot be removed (Problem: the line says why
        /// and there is no box - RemoveFromUse.ItemProblem) and the confirmation's sentence when it can (Confirm).
        /// </summary>
        [Command("card", ReadOnly = true)]
        public object Card(CommandRequest<ItemCardFormData> request)
        {
            var form = request.Form;
            var context = request.Context;
            var data = context.Data;
            var stock = new StockBook(context);
            var code = form.ItemCode?.Trim() ?? "";
            var item = stock.ItemByCode(code);
            var removed = item is null && code.Length > 0 ? RemovedItem(data, code) : null;
            var unitCode = form.Unit?.Trim() ?? "";

            // Stock and tracking
            var tracking = Enum.TryParse<ItemTracking>(form.Tracking?.Trim(), ignoreCase: true, out var how) ? how : ItemTracking.None;
            var reorder = (form.ReorderLevels ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r.Warehouse) && r.ReorderLevel is not null)
                .Select(r => ItemCardSummary.Reorder(r.Warehouse!.Trim(), r.ReorderLevel!.Value, r.ReorderQuantity))
                .ToList();
            var barcodes = (form.Barcodes ?? []).Count(b => !string.IsNullOrWhiteSpace(b.Barcode));
            var otherUnits = (form.OtherUnits ?? [])
                .Where(u => !string.IsNullOrWhiteSpace(u.Unit) && u.Factor is not null)
                .Select(u => ItemCardSummary.OtherUnit(u.Unit!.Trim(), u.Factor!.Value, unitCode))
                .ToList();

            // Price, tax and size: each price with its list's currency.
            var currencies = Currencies.All(data);
            var lists = PriceListUse.InUse(data)
                .GroupBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => currencies.GetValueOrDefault(g.First().CurrencyId), StringComparer.OrdinalIgnoreCase);
            var prices = (form.Prices ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.PriceList) && p.UnitPrice is not null)
                .Select(p => lists.GetValueOrDefault(p.PriceList!.Trim()) is { } currency
                    ? $"{p.PriceList!.Trim()} {currency.Code} {Money.PriceText(p.UnitPrice!.Value, currency)}"
                    : $"{p.PriceList!.Trim()} {ItemLines.Number(p.UnitPrice!.Value)}")
                .ToList();

            // The default tax, by its Id: its name as it is now; one taken out of use is what Save would refuse, said in the summary.
            var taxProblem = Inventory.Taxes.DefaultProblem(context, form.TaxRateId) is string problem ? "Tax: " + problem : null;
            var taxName = Inventory.Taxes.Find(Inventory.Taxes.Of(context, [form.TaxRateId]), form.TaxRateId)?.Name;

            // Recipes (what Save would refuse is said in the summary)
            var (recipes, recipeProblem) = RecipeRows.Read(form.Recipes);

            // Suppliers, by their names
            var supplierCodes = (form.Suppliers ?? []).Select(s => s.CompanyCode?.Trim()).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
            var supplierNames = data.Query<Company>().Where(c => !c.IsDeleted && supplierCodes.Contains(c.Code)).ToList()
                .GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);
            var suppliers = (form.Suppliers ?? [])
                .Where(s => !string.IsNullOrWhiteSpace(s.CompanyCode))
                .Select(s => (supplierNames.GetValueOrDefault(s.CompanyCode!.Trim()) ?? s.CompanyCode!.Trim(), s.LeadTimeDays));

            return new
            {
                Exists = item is not null || removed is not null,
                Removed = item is null && removed is not null,
                Problem = item is null ? null : RemoveFromUse.ItemProblem(context, item.Id),
                Confirm = item is null ? null : ConfirmRemoval(context, item),
                Summaries = new
                {
                    Stock = ItemCardSummary.Stock(tracking, form.LotPrefix, form.ShelfLifeDays, reorder, barcodes, otherUnits),
                    Price = taxProblem ?? ItemCardSummary.PriceTaxSize(taxName, prices, form.WeightKg, form.LengthMm, form.WidthMm, form.HeightMm),
                    Recipes = recipeProblem ?? ItemCardSummary.Recipes(recipes),
                    Alternates = ItemCardSummary.Alternates((form.Alternates ?? [])
                        .Where(a => !string.IsNullOrWhiteSpace(a.ItemCode))
                        .Select(a => (a.ItemCode!.Trim(), a.EitherWay == true))),
                    Suppliers = ItemCardSummary.Suppliers(suppliers, madeHere: recipes.Any(r => r.Parts.Count > 0)),
                    Brand = ItemCardSummary.BrandModelFiles(form.Brand, form.Model, form.Documents?.Count ?? 0)
                },
                Problems = new { Recipes = recipeProblem is not null, Price = taxProblem is not null }
            };
        }

        /// <summary>
        /// The confirmation's sentence before an item is removed from use (EXPERIENCE.md "Remove from use": what is affected - its
        /// open orders): "Remove DK-140 Oak desk 140 × 70 from use? 12 pcs are still to be delivered on sale 1048. Removed, it can't
        /// be ordered, made or sold any more; its records and history stay."
        /// </summary>
        private static string ConfirmRemoval(IFlowContext context, Item item)
        {
            var unit = new StockBook(context).UnitOf(item);
            var affected = new List<string>();
            if (OrderProgress.ToDeliver(context, Sale.SaleFlow.DeliverStep, [item.Id]).GetValueOrDefault(item.Id) is { Quantity: > 0 } going)
                affected.Add($"{ItemLines.Text(going.Quantity, unit, withUnit: true)} {(going.Quantity == 1 ? "is" : "are")} still to be delivered on {Orders("sale", going.Numbers)}");
            if (OrderProgress.OnOrder(context, Purchase.PurchaseFlow.ReceiveStep, [item.Id]).GetValueOrDefault(item.Id) is { Quantity: > 0 } coming)
                affected.Add($"{ItemLines.Text(coming.Quantity, unit, withUnit: true)} {(coming.Quantity == 1 ? "is" : "are")} still to come on {Orders("purchase", coming.Numbers)}");
            var said = affected.Count == 0 ? "" : string.Join(" and ", affected) + ". ";
            return $"Remove {item.Code} {item.Name} from use? {said}Removed, it can't be ordered, made or sold any more; its records and history stay.";
        }

        // "sale 1048", "sales 1048 and 1050".
        private static string Orders(string kind, IReadOnlyList<long> numbers) =>
            numbers.Count == 1 ? $"{kind} {numbers[0]}" : $"{kind}s {string.Join(", ", numbers.Take(numbers.Count - 1))} and {numbers[^1]}";

        // The latest item removed from use with this code (one an item in use has is never meant).
        private static Item? RemovedItem(IProcessData data, string code) =>
            data.Query<Item>().Where(i => i.IsDeleted && i.Code == code).ToList()
                .OrderByDescending(i => i.UpdatedAt ?? i.CreatedAt).FirstOrDefault();
    }
}
