using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// How far one line of a purchase or a sale has come: Ordered (the line's quantity), Done (received - its
    /// <see cref="PurchaseReceipt"/>s - or delivered - its <see cref="SaleDelivery"/>s - so far, added up), in the item's unit.
    /// Remaining is what is still to come or to go (0 once all of it, or more, came).
    /// </summary>
    public sealed record LineProgress(Guid LineId, Guid OrderId, Guid ItemId, decimal Ordered, decimal Done)
    {
        public decimal Remaining => Done >= Ordered ? 0 : Ordered - Done;

        /// <summary>All of it came (or went): the line takes no more.</summary>
        public bool IsFinished => Done >= Ordered;
    }

    /// <summary>How much of an order has come (or gone): nothing yet, part of it, or all of it.</summary>
    public enum OrderFill { Nothing, Part, All }

    /// <summary>What is still to come or to go of an item over the open orders, and their Process Nos.</summary>
    public sealed record Outstanding(decimal Quantity, IReadOnlyList<long> Numbers);

    /// <summary>
    /// An order's progress, derived on every read and never stored (user decision 2026-10-11: no received / delivered column):
    /// per line ordered, done so far, remaining - from the receipt and delivery rows the steps wrote, the ones this very call
    /// wrote included. The one place for the Receive and Deliver steps, the conditions of their paths back to themselves,
    /// the reports and what is on order. Reads only.
    ///
    /// A purchase's and a sale's lines are written from the quote on (2026-11-25), so a quote, an order waiting for approval
    /// and a rejected one have lines too; nothing is received or delivered before approval. What is on order and what is to
    /// deliver (<see cref="OnOrder"/>, <see cref="ToDeliver"/>) count only the orders approved and still open: those waiting
    /// at their Receive goods / Deliver step - the caller gives that step's Id (the module does not know the areas' designs:
    /// Buy's PurchaseFlow.ReceiveStep, Sale's SaleFlow.DeliverStep).
    ///
    ///   var lines = OrderProgress.OfPurchase(request.Context.Data, request.Context.InstanceId);
    ///   bool moreToCome = OrderProgress.Fill(lines) != OrderFill.All;
    /// </summary>
    public static class OrderProgress
    {
        /// <summary>A purchase's lines with what was received of each (its lines are there from its quote on; nothing is received before approval).</summary>
        public static List<LineProgress> OfPurchase(IProcessData data, Guid purchaseId) =>
            OfPurchases(data, [purchaseId]).GetValueOrDefault(purchaseId) ?? [];

        /// <summary>Several purchases at once (purchase -> its lines): for a report's rows.</summary>
        public static Dictionary<Guid, List<LineProgress>> OfPurchases(IProcessData data, IReadOnlyCollection<Guid> purchaseIds)
        {
            var ids = purchaseIds.Distinct().ToList();
            var lines = data.Query<PurchaseLine>().Where(l => ids.Contains(l.PurchaseId))
                .Select(l => new { l.Id, l.PurchaseId, l.ItemId, l.Quantity }).ToList();
            var lineIds = lines.Select(l => l.Id).ToList();
            var done = data.Query<PurchaseReceipt>().Where(r => lineIds.Contains(r.PurchaseLineId))
                .Select(r => new { r.PurchaseLineId, r.Quantity }).ToList()
                .GroupBy(r => r.PurchaseLineId).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));
            return lines.GroupBy(l => l.PurchaseId).ToDictionary(g => g.Key,
                g => g.Select(l => new LineProgress(l.Id, l.PurchaseId, l.ItemId, l.Quantity, done.GetValueOrDefault(l.Id))).ToList());
        }

        /// <summary>A sale's lines with what was delivered of each (its lines are there from its quote on; nothing is delivered before approval).</summary>
        public static List<LineProgress> OfSale(IProcessData data, Guid saleId) =>
            OfSales(data, [saleId]).GetValueOrDefault(saleId) ?? [];

        /// <summary>Several sales at once (sale -> its lines): for a report's rows.</summary>
        public static Dictionary<Guid, List<LineProgress>> OfSales(IProcessData data, IReadOnlyCollection<Guid> saleIds)
        {
            var ids = saleIds.Distinct().ToList();
            var lines = data.Query<SaleLine>().Where(l => ids.Contains(l.SaleId))
                .Select(l => new { l.Id, l.SaleId, l.ItemId, l.Quantity }).ToList();
            var lineIds = lines.Select(l => l.Id).ToList();
            var done = data.Query<SaleDelivery>().Where(d => lineIds.Contains(d.SaleLineId))
                .Select(d => new { d.SaleLineId, d.Quantity }).ToList()
                .GroupBy(d => d.SaleLineId).ToDictionary(g => g.Key, g => g.Sum(d => d.Quantity));
            return lines.GroupBy(l => l.SaleId).ToDictionary(g => g.Key,
                g => g.Select(l => new LineProgress(l.Id, l.SaleId, l.ItemId, l.Quantity, done.GetValueOrDefault(l.Id))).ToList());
        }

        /// <summary>
        /// How much of an order has come: All when it has lines and every one is finished; Nothing when none of them has
        /// anything yet (or it has no lines); Part otherwise.
        /// </summary>
        public static OrderFill Fill(IEnumerable<LineProgress> lines)
        {
            var list = lines.ToList();
            if (list.Count == 0 || list.All(l => l.Done <= 0))
                return OrderFill.Nothing;
            return list.All(l => l.IsFinished) ? OrderFill.All : OrderFill.Part;
        }

        /// <summary>Whether an order is complete: it has lines and all of each came (or went).</summary>
        public static bool IsComplete(IEnumerable<LineProgress> lines) => Fill(lines) == OrderFill.All;

        /// <summary>
        /// The items of an order's lines by code (case does not matter), the ones removed from use too: an order keeps what it
        /// was made with, so its receiving and its delivering still find an item removed after it was ordered. Reads only.
        /// </summary>
        public static Dictionary<string, Item> ItemsOf(IProcessData data, IEnumerable<LineProgress> lines)
        {
            var ids = lines.Select(l => l.ItemId).Distinct().ToList();
            return ids.Count == 0
                ? new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase)
                : data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList()
                    .GroupBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// What is on order now (item -> still to come, and the purchases): the lines of the purchases approved and still open
        /// - running and waiting at their Receive goods step (receiveStepId: that design step's Id); a quote, an order not yet
        /// sent or waiting for approval is not on order - less what was received of them. Purchases carry no warehouse: it
        /// comes to the default one. itemIds: only these items (null: every item).
        /// </summary>
        public static Dictionary<Guid, Outstanding> OnOrder(IFlowContext context, Guid receiveStepId, IReadOnlyCollection<Guid>? itemIds = null)
        {
            var open = WaitingAt(context, receiveStepId);
            return Still(OfPurchases(context.Data, open.Keys.ToList()), open, itemIds);
        }

        /// <summary>
        /// What the sales approved and still open have to deliver (item -> still to go, and the sales): the lines of the sales
        /// running and waiting at their Deliver step (deliverStepId: that design step's Id) - a quote, an order not yet sent or
        /// waiting for approval asks nothing of the shelf yet - less what was delivered of them. From the default warehouse.
        /// itemIds: only these items (null: every item).
        /// </summary>
        public static Dictionary<Guid, Outstanding> ToDeliver(IFlowContext context, Guid deliverStepId, IReadOnlyCollection<Guid>? itemIds = null)
        {
            var open = WaitingAt(context, deliverStepId);
            return Still(OfSales(context.Data, open.Keys.ToList()), open, itemIds);
        }

        // The processes running with a task waiting at this design step - the step where an order's goods move, so the order
        // was approved and is still open (an open task: no action taken on it yet) -, with their Process Nos.
        private static Dictionary<Guid, long> WaitingAt(IFlowContext context, Guid moveStep) =>
            (from s in context.Query<WorkflowStep>()
             where s.TemplateWorkflowStepId == moveStep && s.WorkflowStepActionId == null
             join r in context.Query<WorkflowInstance>() on s.WorkflowInstanceId equals r.Id
             where r.Status == ProcessStatus.Running
             select new { r.Id, r.RequestNumber })
            .ToList()
            .GroupBy(o => o.Id)
            .ToDictionary(g => g.Key, g => g.First().RequestNumber);

        // The remaining of open orders' lines by item, with the orders' numbers (oldest first).
        private static Dictionary<Guid, Outstanding> Still(Dictionary<Guid, List<LineProgress>> orders, Dictionary<Guid, long> numbers,
            IReadOnlyCollection<Guid>? itemIds)
        {
            var wanted = itemIds?.ToHashSet();
            return orders.Values.SelectMany(l => l)
                .Where(l => l.Remaining > 0 && (wanted is null || wanted.Contains(l.ItemId)))
                .GroupBy(l => l.ItemId)
                .ToDictionary(g => g.Key, g => new Outstanding(g.Sum(l => l.Remaining),
                    g.Select(l => numbers[l.OrderId]).Distinct().Order().ToList()));
        }
    }
}
