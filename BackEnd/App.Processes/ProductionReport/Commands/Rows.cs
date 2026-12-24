using System.Globalization;
using App.Processes.Inventory;
using App.Processes.Production;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.ProductionReport
{
    public sealed partial class ProductionReportProcess
    {
        /// <summary>
        /// The production orders as the Find row asks - the item's code or name, the Period they started in (on the company's
        /// clock), Show - not finished first, then the newest: each with its item and unit, how many were ordered, made
        /// (ProductionRules.Made) and scrapped (its runs), the days it started and finished, the product's lot or serial numbers
        /// born at its Done, the performance of its runs, and where it is (WhereItIs: the state, the step and whom it waits
        /// for - an administrator's cancel is Cancelled, never open). An order not finished opens onto the parts set aside for
        /// it - what it was sent with, the quantity under Ordered; a made or cancelled order has nothing set aside and does not
        /// open. Its number opens its page.
        /// </summary>
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<ProductionReportFormData> request) =>
            request.Arg<Guid?>("parent") is Guid parent ? SetAside(request.Context, parent) : Orders(request.Context, request.Form);

        private static object Orders(IFlowContext context, ProductionReportFormData form)
        {
            var data = context.Data;
            var clock = CompanyClock.Of(context);
            var rows = from p in data.Query<ProductionItem>()
                       join r in context.Query<WorkflowInstance>() on p.ProductionId equals r.Id
                       join i in data.Query<Item>() on p.ItemId equals i.Id
                       select new { o = p, r, i };
            var text = form.ItemCode?.Trim() ?? "";
            if (text != "")
                rows = rows.Where(x => x.i.Code.Contains(text) || x.i.Name.Contains(text));
            var (onOrAfter, before) = ReportPeriod.Bounds(form.Period, clock, context.UtcNow, form.From, form.To);
            if (onOrAfter is DateTime since)
                rows = rows.Where(x => x.r.StartedAt >= since);
            if (before is DateTime until)
                rows = rows.Where(x => x.r.StartedAt < until);
            if (ReportRules.OnlyOpen(form.Show))
                rows = rows.Where(x => x.r.Status == ProcessStatus.Running);
            else if (ReportRules.OnlyEnded(form.Show))
                rows = rows.Where(x => x.r.Status != ProcessStatus.Running);
            var orders = rows.ToList();
            if (orders.Count == 0)
                return orders;

            var places = WhereItIs.Read(context, orders.Select(x => x.r.Id));
            var madeIds = orders.Select(x => x.o.Id).ToList();
            var runs = data.Query<ProductionLog>().Where(l => madeIds.Contains(l.ProductionItemId)).ToList().ToLookup(l => l.ProductionItemId);
            var productionIds = orders.Select(x => x.r.Id).ToList();
            var lots = (from l in data.Query<ItemLot>()
                        join s in context.Query<WorkflowStep>() on l.WorkflowStepId equals s.Id
                        where productionIds.Contains(s.WorkflowInstanceId)
                        select new { s.WorkflowInstanceId, l.ItemId, l.Number })
                .ToList();
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            return orders
                .Select(x => (Order: x, Place: places[x.r.Id], Runs: runs[x.o.Id].ToList()))
                .Select(x => (x.Order, x.Place, x.Runs, Outcome: ProductionRules.Outcome(x.Place)))
                .Where(x => ReportRules.Shows(form.Show, x.Outcome))
                .OrderBy(x => x.Outcome == ProductionOutcome.Open ? 0 : 1)
                .ThenByDescending(x => x.Order.r.StartedAt)
                .Select(x =>
                {
                    var (order, place, logged, outcome) = x;
                    var made = ProductionRules.Made(outcome, order.o.Quantity, logged);
                    return new
                    {
                        order.o.Id,
                        No = order.r.RequestNumber.ToString(CultureInfo.InvariantCulture),
                        Item = order.i.Name,
                        Unit = units[order.i.UnitOfMeasureId].Code,
                        Ordered = ItemLines.Shown(order.o.Quantity),
                        Made = made is decimal count ? ItemLines.Shown(count) : (decimal?)null,
                        Scrap = ItemLines.Shown(logged.Sum(l => l.ScrapQuantity)),
                        Started = clock.Day(order.r.StartedAt),
                        Finished = outcome != ProductionOutcome.Open && order.r.CompletedAt is DateTime done ? clock.Day(done) : "—",
                        Lot = ReportRules.LotText(lots.Where(l => l.WorkflowInstanceId == order.r.Id && l.ItemId == order.o.ItemId).Select(l => l.Number)),
                        Performance = ProductionRules.Performance(logged),
                        Where = place.Cell(ProductionRules.State(outcome, logged.Sum(l => l.Quantity))),
                        HasChildren = outcome == ProductionOutcome.Open, // its parts are set aside
                        ProcessNo = order.r.RequestNumber
                    };
                })
                .ToList();
        }

        // What an order not finished holds: the parts it was sent with (its list, on the last level - an alternate as itself),
        // by code, the quantity under Ordered. Nothing once it has ended: its parts are no longer set aside.
        private static object SetAside(IFlowContext context, Guid productionItemId)
        {
            var data = context.Data;
            var open = (from p in data.Query<ProductionItem>()
                        join r in context.Query<WorkflowInstance>() on p.ProductionId equals r.Id
                        where p.Id == productionItemId && r.Status == ProcessStatus.Running
                        select p.Id)
                .ToList()
                .Count > 0;
            if (!open)
                return new List<object>();
            var held = data.Query<ProductionItemPart>().Where(l => l.ProductionItemId == productionItemId).ToList()
                .GroupBy(l => l.ItemId)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
            var ids = held.Keys.ToList();
            if (ids.Count == 0)
                return new List<object>();
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            return data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList()
                .OrderBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
                .Select(i => new
                {
                    i.Id,
                    No = i.Code,
                    Item = i.Name,
                    Unit = units[i.UnitOfMeasureId].Code,
                    Ordered = ItemLines.Shown(held[i.Id]),
                    HasChildren = false
                })
                .ToList();
        }
    }
}
