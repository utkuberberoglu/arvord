using App.Processes.Inventory;
using App.Processes.Purchase;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.PurchaseReport
{
    public sealed partial class PurchaseReportProcess
    {
        /// <summary>
        /// Every purchase the Find row asks for (supplier, an item on one of its lines, started in the period - days on the
        /// company's clock, as the day it started is shown -, where it is), the running ones first, then the newest: its
        /// number (opens its page), supplier, start, how many lines, its total with tax - each line's own - in its own currency (amounts in two currencies are never added up) and where it is - the state word, and under it
        /// the step it waits on and whom (WhereItIs), or who rejected it. A row ({parent}) opens onto its lines in the list's
        /// own columns: the item's code and name, the quantity under Lines, the line's amount before tax under Amount.
        /// </summary>
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<PurchaseReportFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var currencies = Currencies.All(data);
            if (request.Arg<Guid?>("parent") is Guid parent)
                return LinesOf(data, parent, currencies);

            var form = request.Form;
            var clock = CompanyClock.Of(context);
            var (from, to) = ReportPeriod.Bounds(form.Period, clock, context.UtcNow, form.From, form.To);
            var orders = from o in data.Query<Inventory.Purchase>()
                         join r in context.Query<WorkflowInstance>() on o.Id equals r.Id
                         join c in data.Query<Company>() on o.CompanyId equals c.Id
                         select new { o.Id, o.CompanyId, o.CurrencyId, r.RequestNumber, r.StartedAt, Supplier = c.Name };
            if (form.SupplierId is Guid supplier)
                orders = orders.Where(o => o.CompanyId == supplier);
            if (from is DateTime first)
                orders = orders.Where(o => o.StartedAt >= first);
            if (to is DateTime end)
                orders = orders.Where(o => o.StartedAt < end);
            if (form.Item?.Trim() is { Length: > 0 } code)
            {
                var items = data.Query<Item>().Where(i => i.Code == code).Select(i => i.Id).ToList();
                var having = data.Query<PurchaseLine>().Where(l => items.Contains(l.ItemId)).Select(l => l.PurchaseId).Distinct().ToList();
                orders = orders.Where(o => having.Contains(o.Id));
            }
            var found = orders.ToList();
            if (found.Count == 0)
                return Array.Empty<object>();

            var ids = found.Select(o => o.Id).ToList();
            var all = data.Query<PurchaseLine>().Where(l => ids.Contains(l.PurchaseId)).ToList();
            var lines = all.ToLookup(l => l.PurchaseId);
            var taxes = Inventory.Taxes.Of(context, all.Select(l => l.TaxRateId)); // each line's own tax, taken out of use or not
            var progress = OrderProgress.OfPurchases(data, ids);
            var places = WhereItIs.Read(context, ids);
            var rejectedBy = RejectedBy(context, ids);
            return found
                .Select(o =>
                {
                    var place = places[o.Id];
                    var state = PurchaseFlow.StateOf(place, OrderProgress.Fill(progress.GetValueOrDefault(o.Id) ?? []));
                    var currency = currencies[o.CurrencyId];
                    var own = lines[o.Id].ToList();
                    var total = Money.Totals(own.Select(l => new DocumentLine(l.Quantity, l.UnitPrice, l.DiscountPercent, Inventory.Taxes.Find(taxes, l.TaxRateId))), currency).Total;
                    return new
                    {
                        o.Id,
                        ProcessNo = o.RequestNumber,
                        No = o.RequestNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        o.Supplier,
                        StartedAt = o.StartedAt,
                        Started = clock.Day(o.StartedAt),
                        Lines = own.Count,
                        Amount = Money.WithCode(total, currency),
                        State = state,
                        Where = state == TradeState.Rejected && rejectedBy.TryGetValue(o.Id, out var who) ? state.Cell("by " + who) : place.Cell(state),
                        HasChildren = own.Count > 0
                    };
                })
                .Where(r => PurchaseFind.Shows(form.Show, r.State))
                .OrderBy(r => PurchaseFind.IsEnded(r.State))
                .ThenByDescending(r => r.StartedAt)
                .ThenByDescending(r => r.ProcessNo)
                .Select(r => new { r.Id, r.ProcessNo, r.No, r.Supplier, r.Started, r.Lines, r.Amount, r.Where, r.HasChildren })
                .ToList();
        }

        // A purchase's lines in the list's own columns: code under No., name under Supplier, quantity under Lines, the amount
        // before tax under Amount.
        private static object LinesOf(IProcessData data, Guid purchase, Dictionary<Guid, Currency> currencies)
        {
            var currencyId = data.Query<Inventory.Purchase>().Where(o => o.Id == purchase).Select(o => (Guid?)o.CurrencyId).FirstOrDefault();
            if (currencyId is not Guid id || !currencies.TryGetValue(id, out var currency))
                return Array.Empty<object>();
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            return (from l in data.Query<PurchaseLine>()
                    where l.PurchaseId == purchase
                    join i in data.Query<Item>() on l.ItemId equals i.Id
                    select new { l.Id, i.Code, i.Name, i.UnitOfMeasureId, l.Quantity, l.UnitPrice, l.DiscountPercent })
                .ToList()
                .OrderBy(l => l.Code, StringComparer.OrdinalIgnoreCase)
                .Select(l => new
                {
                    l.Id,
                    No = l.Code,
                    Supplier = l.Name,
                    Started = "",
                    Lines = ItemLines.Text(l.Quantity, units[l.UnitOfMeasureId], withUnit: true),
                    Amount = Money.WithCode(Money.Line(new DocumentLine(l.Quantity, l.UnitPrice, l.DiscountPercent), currency).Net, currency),
                    HasChildren = false
                })
                .ToList();
        }

        // Who rejected each rejected purchase (the person who took its Reject), by purchase.
        private static Dictionary<Guid, string> RejectedBy(IFlowContext context, IReadOnlyCollection<Guid> purchases)
        {
            var reject = PurchaseFlow.Reject;
            var ids = purchases.ToList();
            return (from s in context.Query<WorkflowStep>()
                    where ids.Contains(s.WorkflowInstanceId)
                    join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                    where a.TemplateWorkflowStepActionId == reject
                    join u in context.Query<User>() on a.UserId equals u.Id
                    select new { s.WorkflowInstanceId, u.FirstName, u.LastName })
                .ToList()
                .GroupBy(r => r.WorkflowInstanceId)
                .ToDictionary(g => g.Key, g => $"{g.First().FirstName} {g.First().LastName}");
        }
    }
}
