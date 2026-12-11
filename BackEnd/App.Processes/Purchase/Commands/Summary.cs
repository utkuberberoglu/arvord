using System.Globalization;
using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>
        /// What Buy's page shows beside its fields, worked out here (page.js only draws it; read-only, so whoever may see the
        /// purchase gets it on a step still open): the step's sentence - whose step it is and what it asks, or after a Send
        /// back the approver's reason with who and when; the totals of the lines (<see cref="Money.Totals(IEnumerable{DocumentLine}, Currency)"/>,
        /// never stored); the closed sections' summaries ("More details", "Order lines and prices"); the receiving rows already
        /// finished (nothing remains, nothing typed: muted, as Sale's delivery rows); and the warnings that stop nothing - a
        /// line below the supplier's least order (<see cref="SupplierPrices.BelowMinimum"/>), a line whose unit price is not the
        /// supplier's valid price for its quantity (<see cref="SupplierPrices.Best(IEnumerable{SupplierPrice}, decimal, DateTime)"/>),
        /// more received now than remains.
        /// The worked-out cells are worked out again first (PurchaseLines), as the page rules do.
        /// </summary>
        [Command("summary", ReadOnly = true)]
        public object Summary(CommandRequest<PurchaseFormData> request)
        {
            var context = request.Context;
            var form = request.Form;
            var data = context.Data;
            var step = context.StepId;
            if (step == PurchaseFlow.QuoteStep || step == PurchaseFlow.OrderStep)
                PurchaseLines.Work(context, form);
            else if (step == PurchaseFlow.ReceiveStep)
                PurchaseLines.WorkReceived(context, form);
            var currency = Currencies.ByCode(data, form.Currency);
            var rows = form.Lines ?? [];
            var taxes = Inventory.Taxes.ForPurchase(context, rows.Select(r => r.TaxId));
            var priced = rows.Where(r => !string.IsNullOrWhiteSpace(r.ItemCode) && r.Quantity is not null && r.UnitPrice is not null)
                .Select(r => new DocumentLine(r.Quantity!.Value, r.UnitPrice!.Value, r.DiscountPercent, taxes.Find(r.Tax, r.TaxId)))
                .ToList();
            var totals = currency is null || priced.Count == 0 ? null : Money.Totals(priced, currency);
            var lineCount = rows.Count(r => !string.IsNullOrWhiteSpace(r.ItemCode));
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
                Details = Details(data, form),
                Order = lineCount == 0 ? "No lines"
                    : $"{lineCount} line{(lineCount == 1 ? "" : "s")}{(totals is null || currency is null ? "" : " · total " + Money.WithCode(totals.Total, currency))}",
                Received = new
                {
                    Finished = (form.Received ?? [])
                        .Where(r => !string.IsNullOrWhiteSpace(r.ItemCode) && r.Remaining is 0m && r.Quantity is null or 0m)
                        .Select(r => r.ItemCode!.Trim()).ToList()
                },
                Warnings = Warnings(context, form)
            };
        }

        /// <summary>
        /// "Received before": each earlier receiving of this purchase, oldest first - when, by whom, and what came, with the
        /// lot or serial numbers it gave ("Oak top 140 × 70 24 pcs (lot TP-0000012) · Wood glue 25.000 kg").
        /// </summary>
        [Command("received", ReadOnly = true)]
        public object ReceivedBefore(CommandRequest<PurchaseFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var purchase = context.InstanceId;
            var came = (from r in data.Query<PurchaseReceipt>()
                        join l in data.Query<PurchaseLine>() on r.PurchaseLineId equals l.Id
                        where l.PurchaseId == purchase
                        join i in data.Query<Item>() on l.ItemId equals i.Id
                        join s in context.Query<WorkflowStep>() on r.WorkflowStepId equals s.Id
                        join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                        select new { r.WorkflowStepId, r.Quantity, ItemId = i.Id, i.Code, i.Name, i.UnitOfMeasureId, a.CreatedAt, a.UserId })
                .ToList();
            if (came.Count == 0)
                return Array.Empty<object>();
            var steps = came.Select(c => c.WorkflowStepId).Distinct().ToList();
            var lots = data.Query<ItemLot>().Where(l => steps.Contains(l.WorkflowStepId))
                .Select(l => new { l.WorkflowStepId, l.ItemId, l.Number })
                .ToList()
                .GroupBy(l => (l.WorkflowStepId, l.ItemId))
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(l => l.Number).Order(StringComparer.Ordinal).ToList());
            var people = came.Select(c => c.UserId).Distinct().ToList();
            var names = context.Query<User>().Where(u => people.Contains(u.Id)).ToList().ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}");
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            return came.GroupBy(c => c.WorkflowStepId)
                .Select(g => new
                {
                    Id = g.Key,
                    // Stored UTC and read back without its zone: marked UTC, the list shows it in the viewer's time (as the product's own lists do).
                    When = DateTime.SpecifyKind(g.First().CreatedAt, DateTimeKind.Utc),
                    By = names.GetValueOrDefault(g.First().UserId) ?? "—",
                    What = string.Join(" · ", g.OrderBy(c => c.Code, StringComparer.OrdinalIgnoreCase).Select(c =>
                    {
                        var text = $"{c.Name} {ItemLines.Text(c.Quantity, units[c.UnitOfMeasureId], withUnit: true)}";
                        return lots.TryGetValue((g.Key, c.ItemId), out var numbers) ? $"{text} ({PurchaseLines.LotText(numbers)})" : text;
                    }))
                })
                .OrderBy(r => r.When)
                .ToList();
        }

        // Whose step it is and what it asks; after a Send back, the approver's reason with who and when (null: no step here).
        private static object? Sentence(IFlowContext context, PurchaseFormData form)
        {
            var step = context.StepId;
            if (step == PurchaseFlow.OrderStep && context.ArrivedBy is { } arrived && arrived.ActionId == PurchaseFlow.SendBack)
                return new
                {
                    Lead = $"Sent back by {arrived.By?.Name ?? arrived.StepName}",
                    At = arrived.At.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    Text = string.IsNullOrWhiteSpace(form.Reason)
                        ? "Change the order and send it for approval again."
                        : $"“{form.Reason.Trim()}” Change the order and send it for approval again."
                };
            var text = step == PurchaseFlow.QuoteStep && context.ArrivedBy is null ? "write the prices the supplier gave, then make it an order."
                : step == PurchaseFlow.QuoteStep ? "make it an order when you buy; if the supplier gives other prices, change the quote and save it again; if no order will come of it, close the quote and say why below."
                : step == PurchaseFlow.OrderStep ? "check the lines and send the order for approval."
                : step == PurchaseFlow.ApproveStep ? $"approve the order, send it back to {context.Initiator.Name} with what to change, or reject it. Sending back and rejecting need a reason."
                : step == PurchaseFlow.ReceiveStep ? "check what arrived today — Received now holds what remains; change the lines where less came and empty those where nothing did. Receive part keeps the order open for the rest; Receive and close ends it even if something is still missing — then say why below."
                : null;
            return text is null ? null : new { Lead = "Your step", At = (string?)null, Text = text };
        }

        // "More details" read back: "Hannah Ward · 30 days · their ref. LWS-Q-8812 · valid until 10 Dec 2026"; "None" when empty.
        private static string Details(IProcessData data, PurchaseFormData form)
        {
            var parts = new List<string>();
            if (form.Contact is { } contact)
                parts.Add(contact.Text);
            if (form.PaymentDays is long days)
                parts.Add(days == 1 ? "1 day" : $"{days} days");
            if (!string.IsNullOrWhiteSpace(form.TheirReference))
                parts.Add("their ref. " + form.TheirReference.Trim());
            if (form.ValidUntil is DateTime until)
                parts.Add("valid until " + TradeState.Day(until));
            return parts.Count == 0 ? "None" : string.Join(" · ", parts);
        }

        // What to look at, stopping nothing: on the quote and the order a line below the supplier's least order, and a line whose
        // unit price is not the supplier's valid price for its quantity (the price fills only while empty, so a quantity changed
        // afterwards keeps the old one; what was typed is never changed); on receiving a row that brings more than remains.
        private static List<string> Warnings(IFlowContext context, PurchaseFormData form)
        {
            var warnings = new List<string>();
            var data = context.Data;
            var step = context.StepId;
            if ((step == PurchaseFlow.QuoteStep || step == PurchaseFlow.OrderStep) && form.Supplier?.Id is Guid supplier && form.Lines is { Count: > 0 } lines)
            {
                var items = ItemLines.ByCode(data, lines.Select(l => l.ItemCode));
                var currency = Currencies.ByCode(data, form.Currency);
                var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
                var prices = new Dictionary<Guid, List<SupplierPrice>>();
                DateTime? today = null; // the company's, read once and only when a price is compared
                for (var index = 0; index < lines.Count; index++)
                {
                    var line = lines[index];
                    if (line.ItemCode?.Trim() is not { Length: > 0 } code || !items.TryGetValue(code, out var item) || line.Quantity is not decimal quantity || quantity <= 0)
                        continue;
                    if (SupplierPrices.BelowMinimum(context, supplier, item, quantity) is string below)
                        warnings.Add(below);
                    if (line.UnitPrice is not decimal typed || currency is null || !units.TryGetValue(item.UnitOfMeasureId, out var unit))
                        continue;
                    if (!prices.TryGetValue(item.Id, out var offered))
                        prices[item.Id] = offered = SupplierPrices.Of(data, supplier, item.Id, currency.Id);
                    if (SupplierPrices.Best(offered, quantity, today ??= CompanyClock.TodayOf(context)) is { } best && best.UnitPrice != typed)
                        warnings.Add($"Lines, row {index + 1}: this supplier's price for {ItemLines.Text(quantity, unit, withUnit: true)} of {item.Code} is "
                            + $"{currency.Code} {Money.PriceText(best.UnitPrice, currency)}, not {Money.PriceText(typed, currency)}. Change the unit price if you buy at the supplier's price.");
                }
            }
            if (step == PurchaseFlow.ReceiveStep && form.Received is { Count: > 0 } received)
                foreach (var row in received)
                    if (row.Quantity is decimal now && row.Remaining is decimal remaining && now > remaining)
                        warnings.Add($"{row.ItemCode} {row.ItemName}: {ItemLines.Number(now)} {row.Unit} came now and {ItemLines.Number(remaining)} remained - {ItemLines.Number(now - remaining)} more than ordered. It is taken as it came.");
            return warnings;
        }

        // A signed amount with a real minus ("−173.00"), as the totals write a discount.
        private static string Signed(string amount) => amount.StartsWith('-') ? "−" + amount[1..] : amount;
    }
}
