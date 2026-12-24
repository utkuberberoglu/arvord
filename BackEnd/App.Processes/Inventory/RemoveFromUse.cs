using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// What stops a record from being removed from use (its soft delete), as one sentence a person can act on - null when
    /// nothing does. The page shows it in place of the box (EXPERIENCE.md "Remove from use"); the save refuses with it. Reads
    /// only.
    /// </summary>
    public static class RemoveFromUse
    {
        /// <summary>
        /// Why an item cannot be removed from use: it still has stock in a warehouse, it is on a production not finished
        /// (made by it, or on its list of parts), or it is a part in a recipe of another item in use. Null: it may go.
        /// </summary>
        public static string? ItemProblem(IFlowContext context, Guid itemId)
        {
            var data = context.Data;
            var item = data.Query<Item>().FirstOrDefault(i => i.Id == itemId);
            if (item is null)
                return "There is no such item.";
            var unit = data.Query<UnitOfMeasure>().First(u => u.Id == item.UnitOfMeasureId);
            var reasons = new List<string>();

            var kept = WarehouseStock.ReadyByWarehouse(data, [itemId]).GetValueOrDefault(itemId) ?? [];
            if (kept.Count > 0)
                reasons.Add($"it still has {string.Join(" and ", kept.Select(k => ItemLines.Text(k.Ready, unit, withUnit: true) + " in " + k.Name))} - deliver, move or count them out first");

            var made = (from p in data.Query<ProductionItem>()
                        where p.ItemId == itemId
                        join r in context.Query<WorkflowInstance>() on p.ProductionId equals r.Id
                        where r.Status == ProcessStatus.Running
                        select r.RequestNumber).ToList();
            var taken = (from l in data.Query<ProductionItemPart>()
                         where l.ItemId == itemId || l.ReplacesItemId == itemId
                         join p in data.Query<ProductionItem>() on l.ProductionItemId equals p.Id
                         join r in context.Query<WorkflowInstance>() on p.ProductionId equals r.Id
                         where r.Status == ProcessStatus.Running
                         select r.RequestNumber).ToList();
            var productions = made.Concat(taken).Distinct().Order().ToList();
            if (productions.Count > 0)
                reasons.Add($"it is on production No. {string.Join(", No. ", productions)}, not finished - finish or cancel {(productions.Count == 1 ? "it" : "them")} first");

            var parents = (from l in data.Query<ItemRecipeLine>()
                           where l.ComponentItemId == itemId
                           join r in data.Query<ItemRecipe>() on l.ItemRecipeId equals r.Id
                           where !r.IsDeleted
                           join p in data.Query<Item>() on r.ItemId equals p.Id
                           where !p.IsDeleted
                           select new { p.Code, p.Name, Recipe = r.Name })
                .ToList()
                .OrderBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
                .Select(p => $"{p.Code} {p.Name} ({p.Recipe})")
                .Distinct()
                .ToList();
            if (parents.Count > 0)
                reasons.Add($"it is a part in the recipe{(parents.Count == 1 ? "" : "s")} of {string.Join(", ", parents)} - take it out of {(parents.Count == 1 ? "that recipe" : "them")} first");

            return reasons.Count == 0 ? null : $"{item.Code} {item.Name} cannot be removed from use: {string.Join("; ", reasons)}.";
        }

        /// <summary>
        /// Why a warehouse cannot be removed from use: it is the default one (every change without a warehouse goes there), it
        /// still holds stock, or a count of it is still open (its Send and its Approve read the warehouse's book, which a
        /// removed warehouse no longer has). countProcessId: the Count process (its TemplateWorkflows Id - the caller knows the
        /// design, as it gives an order's steps to <see cref="OrderProgress"/>); a count names its warehouse on its form. Null:
        /// it may go.
        /// </summary>
        public static string? WarehouseProblem(IFlowContext context, Guid warehouseId, Guid countProcessId)
        {
            var data = context.Data;
            var warehouse = data.Query<Warehouse>().FirstOrDefault(w => w.Id == warehouseId);
            if (warehouse is null)
                return "There is no such warehouse.";
            if (warehouse.IsDefault)
                return $"{warehouse.Name} is the default warehouse: make another warehouse the default first.";
            var items = data.Query<Stock>().Count(s => s.WarehouseId == warehouseId && s.Ready != 0);
            if (items > 0)
                return $"{warehouse.Name} still holds {items} item{(items == 1 ? "" : "s")}: move {(items == 1 ? "it" : "them")} to another warehouse or count {(items == 1 ? "it" : "them")} out first.";
            var named = warehouseId.ToString("D");
            var counts = context.Query<WorkflowInstance>()
                .Where(i => i.TemplateWorkflowId == countProcessId && i.Status == ProcessStatus.Running && i.FormData != null && i.FormData.Contains(named))
                .Select(i => i.RequestNumber)
                .ToList()
                .Order()
                .ToList();
            return counts.Count == 0 ? null
                : $"{warehouse.Name} is being counted (count No. {string.Join(", No. ", counts)}, still open): finish or cancel {(counts.Count == 1 ? "it" : "them")} first.";
        }

        /// <summary>
        /// Why the default warehouse cannot move to another one now: productions not finished hold parts set aside (they left
        /// the default warehouse's Ready when they were sent, Reserved counts them in whichever warehouse is the default, and a
        /// cancel gives them back to it - so moving the default would move them between warehouses unseen). Null: it may move.
        /// </summary>
        public static string? DefaultChangeProblem(IFlowContext context)
        {
            var holding = StockBook.ReservingProductions(context);
            if (holding.Count == 0)
                return null;
            var data = context.Data;
            var main = WarehouseStock.DefaultId(data) is Guid id ? data.Query<Warehouse>().Where(w => w.Id == id).Select(w => w.Name).FirstOrDefault() : null;
            var one = holding.Count == 1;
            return $"The default warehouse cannot change while production No. {string.Join(", No. ", holding)} {(one ? "is" : "are")} not finished: "
                + $"{(one ? "its" : "their")} parts are set aside in {main ?? "the default warehouse"}. Finish or cancel {(one ? "it" : "them")} first.";
        }
    }
}
