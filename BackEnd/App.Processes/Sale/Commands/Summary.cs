using System.Globalization;
using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>
        /// What Sale's pages show beside their fields, worked out here (page.js only draws it; read-only, so whoever may see the
        /// sale gets it on a step still open): the step's sentence - whose step it is and what it asks, or after a Send back the
        /// approver's reason with who and when; the totals of the lines (<see cref="Money.Totals(IEnumerable{DocumentLine}, Currency)"/>,
        /// never stored); the closed sections' summaries ("Delivery and terms", "Order lines and prices"); the rows that need a
        /// look - a line the shelf cannot cover ("Short N", it stops nothing), a delivery row short or going past its order - and
        /// the delivery rows already finished; and the warnings that stop nothing (a unit price that is not the customer's
        /// price-list price, more leaving than remains).
        /// </summary>
        [Command("summary", ReadOnly = true)]
        public object Summary(CommandRequest<SaleFormData> request)
        {
            var context = request.Context;
            var form = request.Form;
            var data = context.Data;
            var step = context.StepId;
            if (step == SaleFlow.QuoteStep || step == SaleFlow.OrderStep)
                SaleLines.Work(context, form);
            else if (step == SaleFlow.DeliverStep)
                SaleLines.WorkDelivered(context, form);

            var currency = Currencies.ByCode(data, form.Currency);
            var rows = form.Lines ?? [];
            var taxes = Inventory.Taxes.ForSale(context, rows.Select(r => r.TaxId));
            var priced = rows.Where(r => !string.IsNullOrWhiteSpace(r.ItemCode) && r.Quantity is not null && r.UnitPrice is not null)
                .Select(r => new DocumentLine(r.Quantity!.Value, r.UnitPrice!.Value, r.DiscountPercent, taxes.Find(r.Tax, r.TaxId)))
                .ToList();
            var totals = currency is null || priced.Count == 0 ? null : Money.Totals(priced, currency);
            var lineCount = rows.Count(r => !string.IsNullOrWhiteSpace(r.ItemCode));
            var delivered = form.Delivered ?? [];
            return new
            {
                Step = Sentence(context, form),
                Totals = totals is null || currency is null ? null : new
                {
                    Lines = Money.Text(totals.Lines, currency),
                    Discount = Signed(Money.Text(totals.Discount, currency)),
                    Net = Money.Text(totals.Net, currency),
                    // No Tax row where no tax is in use and no line has one (null: page.js leaves the row out).
                    Tax = Inventory.Taxes.Shown(context, priced) ? Money.Text(totals.Tax, currency) : null,
                    Total = Money.WithCode(totals.Total, currency)
                },
                Details = Details(form, shipFirst: step == SaleFlow.DeliverStep),
                Order = lineCount == 0 ? "No lines"
                    : $"{lineCount} line{(lineCount == 1 ? "" : "s")}{(totals is null || currency is null ? "" : " · total " + Money.WithCode(totals.Total, currency))}",
                Lines = new
                {
                    Attention = rows.Where(r => !string.IsNullOrWhiteSpace(r.State) && !string.IsNullOrWhiteSpace(r.ItemCode))
                        .Select(r => r.ItemCode!.Trim()).ToList()
                },
                Delivered = new
                {
                    Attention = delivered
                        .Where(r => !string.IsNullOrWhiteSpace(r.ItemCode) && r.Ordered is decimal ordered && r.DeliveredBefore is decimal done
                            && r.Ready is decimal ready && SaleLines.NeedsALook(ordered, done, ready, r.Quantity))
                        .Select(r => r.ItemCode!.Trim()).ToList(),
                    Finished = delivered
                        .Where(r => !string.IsNullOrWhiteSpace(r.ItemCode) && r.Remaining is 0m && r.Quantity is null or 0m)
                        .Select(r => r.ItemCode!.Trim()).ToList()
                },
                Warnings = Warnings(context, form, delivered)
            };
        }

        /// <summary>
        /// "Delivered before": each earlier delivery of this sale, oldest first - when, by whom, and what left, with the serial
        /// numbers chosen ("Oak desk 140 × 70 12 pcs · Standing desk 160 × 80 4 pcs (SD0004127, SD0004128)").
        /// </summary>
        [Command("delivered", ReadOnly = true)]
        public object DeliveredBefore(CommandRequest<SaleFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var sale = context.InstanceId;
            var went = (from d in data.Query<SaleDelivery>()
                        join l in data.Query<SaleLine>() on d.SaleLineId equals l.Id
                        where l.SaleId == sale
                        join i in data.Query<Item>() on l.ItemId equals i.Id
                        join s in context.Query<WorkflowStep>() on d.WorkflowStepId equals s.Id
                        join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                        select new { d.WorkflowStepId, d.Quantity, ItemId = i.Id, i.Code, i.Name, i.UnitOfMeasureId, a.CreatedAt, a.UserId })
                .ToList();
            if (went.Count == 0)
                return Array.Empty<object>();
            var steps = went.Select(w => w.WorkflowStepId).Distinct().ToList();
            var serials = (from d in data.Query<ItemLotDelivery>()
                           where steps.Contains(d.WorkflowStepId)
                           join l in data.Query<ItemLot>() on d.ItemLotId equals l.Id
                           select new { d.WorkflowStepId, l.ItemId, l.Number })
                .ToList()
                .GroupBy(s => (s.WorkflowStepId, s.ItemId))
                .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(s => s.Number).Order(StringComparer.Ordinal)));
            var people = went.Select(w => w.UserId).Distinct().ToList();
            var names = context.Query<User>().Where(u => people.Contains(u.Id)).ToList().ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}");
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            return went.GroupBy(w => w.WorkflowStepId)
                .Select(g => new
                {
                    Id = g.Key,
                    // Stored UTC and read back without its zone: marked UTC, the list shows it in the viewer's time (as the product's own lists do).
                    When = DateTime.SpecifyKind(g.First().CreatedAt, DateTimeKind.Utc),
                    By = names.GetValueOrDefault(g.First().UserId) ?? "—",
                    What = string.Join(" · ", g.OrderBy(w => w.Code, StringComparer.OrdinalIgnoreCase).Select(w =>
                    {
                        var text = $"{w.Name} {ItemLines.Text(w.Quantity, units[w.UnitOfMeasureId], withUnit: true)}";
                        return serials.TryGetValue((g.Key, w.ItemId), out var numbers) ? $"{text} ({numbers})" : text;
                    }))
                })
                .OrderBy(r => r.When)
                .ToList();
        }

        // Whose step it is and what it asks; after a Send back, the approver's reason with who and when (null: no step here).
        private static object? Sentence(IFlowContext context, SaleFormData form)
        {
            var step = context.StepId;
            if (step == SaleFlow.OrderStep && context.ArrivedBy is { } arrived && arrived.ActionId == SaleFlow.SendBack)
                return new
                {
                    Lead = $"Sent back by {arrived.By?.Name ?? arrived.StepName}",
                    At = arrived.At.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    Text = string.IsNullOrWhiteSpace(form.Reason)
                        ? "Change the order and send it for approval again."
                        : $"“{form.Reason.Trim()}” Change the order and send it for approval again."
                };
            var text = step == SaleFlow.QuoteStep && context.ArrivedBy is null
                    ? "write the customer's lines and prices. Make it an order when they order now, or save it as a quote until they answer."
                : step == SaleFlow.QuoteStep ? "when the customer accepts, make it an order; if they ask for other prices, change the quote and save it again; if they decline, close the quote and say why below."
                : step == SaleFlow.OrderStep ? "check the lines and the delivery and terms, then send the order for approval."
                : step == SaleFlow.ApproveStep ? $"approve the order, send it back to {context.Initiator.Name} with what to change, or reject it. Sending back and rejecting need a reason."
                : step == SaleFlow.DeliverStep ? "check what leaves today — Delivered now holds what remains, as far as Ready goes; change the lines that differ, empty those where nothing leaves, and give the serial number of each serial-tracked piece. Deliver part keeps the order open; Deliver and close ends it even if something is still to go — then say why below."
                : null;
            return text is null ? null : new { Lead = "Your step", At = (string?)null, Text = text };
        }

        // "Delivery and terms" read back: "Laura Chen · ship to 2 Wharf Lane, Bristol BS1 6RT · 45 days · their order HHG-PO-30418 ·
        // valid until 15 Dec 2026"; on delivering the address first ("Ship to …"); "None" when empty.
        private static string Details(SaleFormData form, bool shipFirst)
        {
            var parts = new List<string>();
            var shipTo = form.ShippingAddress is { } shipping ? "ship to " + shipping.Text : null;
            if (shipFirst && shipTo is not null)
                parts.Add("Ship to " + form.ShippingAddress!.Text);
            if (form.Contact is { } contact)
                parts.Add(contact.Text);
            if (!shipFirst && shipTo is not null)
                parts.Add(shipTo);
            if (!shipFirst && form.PaymentDays is long days)
                parts.Add(days == 1 ? "1 day" : $"{days} days");
            if (!string.IsNullOrWhiteSpace(form.TheirOrderNo))
                parts.Add("their order " + form.TheirOrderNo.Trim());
            if (!shipFirst && form.ValidUntil is DateTime until)
                parts.Add("valid until " + TradeState.Day(until));
            return parts.Count == 0 ? "None" : string.Join(" · ", parts);
        }

        // What to look at, stopping nothing: on the quote and the order a line whose unit price is not the customer's price-list
        // price (the price fills only while empty, so a customer or currency changed afterwards keeps the old one; what was typed
        // is never changed); on delivering a row that takes more than remains.
        private static List<string> Warnings(IFlowContext context, SaleFormData form, IEnumerable<SaleFormData.DeliveredRow> delivered)
        {
            var warnings = new List<string>();
            var step = context.StepId;
            if ((step == SaleFlow.QuoteStep || step == SaleFlow.OrderStep) && form.Lines is { Count: > 0 } lines
                && Currencies.ByCode(context.Data, form.Currency) is { } currency)
            {
                var items = ItemLines.ByCode(context.Data, lines.Select(l => l.ItemCode));
                var listed = SalePrices.For(context.Data, form.CustomerId, form.Currency, items.Values.Select(i => i.Id).ToList());
                for (var index = 0; index < lines.Count; index++)
                    if (lines[index].ItemCode?.Trim() is { Length: > 0 } code && items.TryGetValue(code, out var item)
                        && lines[index].UnitPrice is decimal typed && listed.TryGetValue(item.Id, out var price) && price != typed)
                        warnings.Add($"Lines, row {index + 1}: the customer's price list has {item.Code} at {currency.Code} {Money.PriceText(price, currency)}, "
                            + $"not {Money.PriceText(typed, currency)}. Change the unit price if you sell at the list price.");
            }
            if (step != SaleFlow.DeliverStep)
                return warnings;
            foreach (var row in delivered)
                if (row.Ordered is decimal ordered && row.DeliveredBefore is decimal done && SaleLines.Over(ordered, done, row.Quantity) is decimal over
                    && row.Remaining is decimal remaining)
                    warnings.Add($"{row.ItemCode} {row.ItemName}: {ItemLines.Number(row.Quantity!.Value)} {row.Unit} leave now and {ItemLines.Number(remaining)} remained - {ItemLines.Number(over)} more than ordered. It is delivered as written.");
            return warnings;
        }

        // A signed amount with a real minus ("−173.00"), as the totals write a discount.
        private static string Signed(string amount) => amount.StartsWith('-') ? "−" + amount[1..] : amount;
    }
}
