using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Quote
{
    public sealed partial class QuoteProcess
    {
        /// <summary>
        /// "Quote" --Save-->: one supplier's price per row, in the store Buy's Quote step writes too (<see cref="QuotedPrices"/>:
        /// the supplier is linked to each item it prices); the same supplier may price an item again. The note is the first of
        /// each price written.
        /// </summary>
        [Action("ff5e75dd-04cc-5812-a3c4-54f74ff48c7c")] // the action's Id (TemplateWorkflowStepActions.Id): "Quote" -> "Save"
        public ActionResult SaveQuoteOnSave(ActionRequest<QuoteFormData> request)
        {
            var form = request.Form;
            var data = request.Context.Data;
            var stock = new StockBook(request.Context);
            var supplierId = form.Supplier?.Id;
            if (supplierId is null || !data.Query<Company>().Any(c => c.Id == supplierId && !c.IsDeleted && c.IsSupplier))
                return ActionResult.Reject("Choose the supplier.");
            var currency = Currencies.ByCode(data, form.Currency);
            if (currency is null)
                return ActionResult.Reject($"Currency: choose one of {Currencies.Codes(data)}.");
            form.Currency = currency.Code;
            var prices = new List<QuotedPrice>();
            var number = 0;
            foreach (var row in form.Lines ?? [])
            {
                number++;
                if (string.IsNullOrWhiteSpace(row.ItemCode) && row.UnitPrice is null && row.Quantity is null)
                    continue;
                var item = stock.ItemByCode(row.ItemCode);
                if (item is null)
                    return ActionResult.Reject($"Prices, row {number}: {(string.IsNullOrWhiteSpace(row.ItemCode) ? "choose the item" : $"there is no item with the code \"{row.ItemCode}\"")}.");
                if (row.UnitPrice is not decimal price || price < 0)
                    return ActionResult.Reject($"Prices, row {number}: give the unit price.");
                if (row.Quantity is <= 0 or > ItemLines.MaxQuantity)
                    return ActionResult.Reject($"Prices, row {number}: the quantity the price is for must be more than zero (or empty).");
                var unit = stock.UnitOf(item);
                if (row.Quantity is decimal amount && !unit.Takes(amount))
                    return ActionResult.Reject($"Prices, row {number}: {item.Code} is counted in {unit.Code}; give {unit.Allowed()}.");
                prices.Add(new QuotedPrice(item, price, row.Quantity));
            }
            if (prices.Count == 0)
                return ActionResult.Reject("Give at least one price.");
            var written = QuotedPrices.Write(request.Context, supplierId.Value, currency, form.ValidUntil, prices, replaceOwn: false, skipKnown: false);
            if (!string.IsNullOrWhiteSpace(form.Note))
                foreach (var price in written)
                    data.Set<SupplierPriceNote>().Add(new SupplierPriceNote { SupplierPriceId = price.Id, Text = form.Note.Trim(), WorkflowStepId = request.Context.RunStepId });
            return ActionResult.Continue();
        }
    }
}
