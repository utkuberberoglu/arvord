using System.Globalization;
using App.Processes.Inventory;
using App.Processes.Sale;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.SalesReport
{
    public sealed partial class SalesReportProcess
    {
        /// <summary>
        /// The sales as the Find row asks (customer, an item on a line, the period they were started in - days on the company's
        /// clock, as the day it started is shown -, where they are), those not closed first, then the newest: each with its
        /// number (its page), customer, their order No., when it started, how many lines, its total with tax - each line's own - in its own currency (never added across currencies), how far its delivery came and where it
        /// is - the state, the step and whom it waits for (<see cref="SaleFlow.StateOf"/>, <see cref="WhereItIs"/>); a rejected one
        /// says by whom. A row ({parent}) opens onto the sale's lines in the list's own columns: the item's code and name, the
        /// quantity under Lines, the line's amount before tax under Amount, what went of it under Delivered.
        /// </summary>
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<SalesReportFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            if (request.Arg<Guid?>("parent") is Guid parent)
                return LinesOf(context, parent);

            var form = request.Form;
            var clock = CompanyClock.Of(context);
            var (from, to) = ReportPeriod.Bounds(form.Period, clock, context.UtcNow, form.From, form.To);
            var query = from o in data.Query<Inventory.Sale>()
                        join r in context.Query<WorkflowInstance>() on o.Id equals r.Id
                        join c in data.Query<Company>() on o.CompanyId equals c.Id
                        select new { o.Id, o.CompanyId, o.CurrencyId, o.ExternalReference, o.ValidUntil, r.RequestNumber, r.StartedAt, Customer = c.Name };
            if (form.CustomerId is Guid customer)
                query = query.Where(s => s.CompanyId == customer);
            if (from is DateTime first)
                query = query.Where(s => s.StartedAt >= first);
            if (to is DateTime before)
                query = query.Where(s => s.StartedAt < before);
            if (form.Item?.Trim() is { Length: > 0 } code)
            {
                var items = data.Query<Item>().Where(i => i.Code == code).Select(i => i.Id).ToList();
                var withItem = data.Query<SaleLine>().Where(l => items.Contains(l.ItemId)).Select(l => l.SaleId).Distinct().ToList();
                query = query.Where(s => withItem.Contains(s.Id));
            }
            var sales = query.ToList();
            if (sales.Count == 0)
                return Array.Empty<object>();

            var ids = sales.Select(s => s.Id).ToList();
            var where = WhereItIs.Read(context, ids);
            var progress = OrderProgress.OfSales(data, ids);
            var currencies = Currencies.All(data);
            var all = data.Query<SaleLine>().Where(l => ids.Contains(l.SaleId))
                .Select(l => new { l.SaleId, l.Quantity, l.UnitPrice, l.DiscountPercent, l.TaxRateId })
                .ToList();
            var lines = all.ToLookup(l => l.SaleId);
            var taxes = Inventory.Taxes.Of(context, all.Select(l => l.TaxRateId)); // each line's own tax, taken out of use or not
            var rejecters = RejectedBy(context, ids);
            return sales
                .Select(s =>
                {
                    var place = where[s.Id];
                    var own = progress.GetValueOrDefault(s.Id) ?? [];
                    var state = SaleFlow.StateOf(place, OrderProgress.Fill(own), s.ValidUntil);
                    return new { Sale = s, Place = place, Lines = own, State = state };
                })
                .Where(x => SalesFind.Shows(form.Show, x.State))
                .OrderBy(x => SalesFind.IsEnded(x.State))
                .ThenByDescending(x => x.Sale.StartedAt)
                .Select(x =>
                {
                    var currency = currencies[x.Sale.CurrencyId];
                    var total = Money.Totals(lines[x.Sale.Id].Select(l => new DocumentLine(l.Quantity, l.UnitPrice, l.DiscountPercent, Inventory.Taxes.Find(taxes, l.TaxRateId))), currency).Total;
                    var count = lines[x.Sale.Id].Count();
                    return new
                    {
                        x.Sale.Id,
                        ProcessNo = x.Place.Number,
                        No = x.Place.Number.ToString(CultureInfo.InvariantCulture),
                        x.Sale.Customer,
                        TheirOrderNo = x.Sale.ExternalReference ?? "",
                        Started = clock.Day(x.Sale.StartedAt),
                        Lines = count,
                        Amount = Money.WithCode(total, currency),
                        Delivery = DeliveryOf(x.State, x.Lines),
                        Where = x.State == TradeState.Rejected && rejecters.TryGetValue(x.Sale.Id, out var by)
                            ? x.State.Cell("by " + by)
                            : x.Place.Cell(x.State),
                        HasChildren = count > 0
                    };
                })
                .ToList();
        }

        // A sale's lines under its row, in the list's own columns.
        private static object LinesOf(IFlowContext context, Guid saleId)
        {
            var data = context.Data;
            var sale = data.Query<Inventory.Sale>().FirstOrDefault(s => s.Id == saleId);
            if (sale is null)
                return Array.Empty<object>();
            var currency = Currencies.All(data)[sale.CurrencyId];
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var done = OrderProgress.OfSale(data, saleId).ToDictionary(p => p.LineId);
            return (from l in data.Query<SaleLine>()
                    where l.SaleId == saleId
                    join i in data.Query<Item>() on l.ItemId equals i.Id
                    select new { l.Id, i.Code, i.Name, i.UnitOfMeasureId, l.Quantity, l.UnitPrice, l.DiscountPercent })
                .ToList()
                .OrderBy(l => l.Code, StringComparer.OrdinalIgnoreCase)
                .Select(l =>
                {
                    var unit = units[l.UnitOfMeasureId];
                    var went = done.TryGetValue(l.Id, out var line) ? line.Done : 0m;
                    return new
                    {
                        l.Id,
                        No = l.Code,
                        Customer = l.Name,
                        TheirOrderNo = "",
                        Started = "",
                        Lines = ItemLines.Text(l.Quantity, unit, withUnit: true),
                        Amount = Money.WithCode(Money.Line(new DocumentLine(l.Quantity, l.UnitPrice, l.DiscountPercent), currency).Net, currency),
                        Delivery = $"{ItemLines.Text(went, unit)} of {ItemLines.Text(l.Quantity, unit, withUnit: true)}",
                        Where = (CellState?)null,
                        HasChildren = false
                    };
                })
                .ToList();
        }

        // How far a sale's delivery came, once it was approved: "1 of 3 lines" (a line counts when all of it went); empty before.
        private static string DeliveryOf(TradeState state, IReadOnlyCollection<LineProgress> lines)
        {
            var approved = state == TradeState.Ordered || state == TradeState.DeliveredInPart || state == TradeState.Closed
                || lines.Any(l => l.Done > 0);
            if (!approved || lines.Count == 0)
                return "";
            return $"{lines.Count(l => l.IsFinished)} of {lines.Count} line{(lines.Count == 1 ? "" : "s")}";
        }

        // Who rejected each rejected sale (the person who took Reject), by sale.
        private static Dictionary<Guid, string> RejectedBy(IFlowContext context, IReadOnlyCollection<Guid> saleIds)
        {
            var ids = saleIds.ToList();
            var reject = SaleFlow.Reject;
            var acted = (from s in context.Query<WorkflowStep>()
                         where ids.Contains(s.WorkflowInstanceId)
                         join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                         where a.TemplateWorkflowStepActionId == reject
                         select new { s.WorkflowInstanceId, a.UserId })
                .ToList();
            var names = new Dictionary<Guid, string>();
            foreach (var row in acted)
                if (context.Organization.FindPerson(row.UserId) is { } person)
                    names[row.WorkflowInstanceId] = person.Name;
            return names;
        }
    }
}
