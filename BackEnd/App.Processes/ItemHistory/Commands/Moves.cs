using App.Processes.Inventory;
using App.Processes.StockCount;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.ItemHistory
{
    public sealed partial class ItemHistoryProcess
    {
        /// <summary>
        /// The item's movements (Inventory.ItemMoves: receipts, deliveries, productions, transfers, repairs - and the counts,
        /// read here from the Count forms), newest first, each with "Ready after": the item's Ready in every warehouse right after
        /// it, worked out back from what is Ready now (never stored; what cannot be known exactly is said in ItemMoves). Then the
        /// Find row: the Period's days (on the company's clock, as "when" is shown) and Show. Each row: its process (No., a
        /// link), when, what happened, the quantity in the item's unit (signed), Ready after ("—" when not known), the warehouse
        /// and who. Plain words, no states: these are facts.
        /// </summary>
        [Command("moves", ReadOnly = true)]
        public object Moves(CommandRequest<ItemHistoryFormData> request)
        {
            var context = request.Context;
            var form = request.Form;
            var stock = new StockBook(context);
            var item = stock.ItemByCode(form.Item);
            if (item is null)
                return Array.Empty<object>();
            var unit = stock.UnitOf(item);
            var counts = CountMoves(context, item, unit);
            var countIds = counts.Select(c => c.InstanceId).OfType<Guid>().ToHashSet();
            var clock = CompanyClock.Of(context);
            var (from, before) = ReportPeriod.Bounds(form.Period, clock, context.UtcNow, form.From, form.To);
            var index = 0;
            return ItemMoves.Of(context, item.Id, [Production.ProductionProcess.DoneActionId], counts)
                .Where(r => (from is null || r.Move.At >= from) && (before is null || r.Move.At < before))
                .Where(r => HistoryRules.Shows(form.Show, r.Move, r.Move.InstanceId is Guid id && countIds.Contains(id)))
                .Select(r => new
                {
                    Id = (index++).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    r.Move.ProcessNo,
                    No = r.Move.ProcessNo?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    When = clock.Day(r.Move.At),
                    What = r.Move.What,
                    Quantity = HistoryRules.Quantity(r.Move, unit),
                    ReadyAfter = r.ReadyAfter is decimal ready ? ItemLines.Text(ready, unit) : "—",
                    r.Move.Warehouse,
                    r.Move.By
                })
                .ToList();
        }

        /// <summary>
        /// The item's counts as movements, from the Count forms: each approved count with a line of the item that was counted -
        /// when it was approved, "Counted: book 35, found 34", the difference it applied (counted - the sheet's book), the count's
        /// warehouse and who counted. A count made before 2026-11-25 (one item, no book: the shelf was set to what was counted)
        /// has no known change.
        /// </summary>
        private static List<ItemMove> CountMoves(IFlowContext context, Item item, UnitOfMeasure unit)
        {
            var sheets = CountSheets.Read(context, CountSheets.StoredAsIs(item.Code) ? item.Code : null)
                .Select(s => (Sheet: s, Line: s.Lines.FirstOrDefault(l => string.Equals(l.ItemCode, item.Code, StringComparison.OrdinalIgnoreCase))))
                .Where(x => x.Line is { Counted: not null })
                .ToList();
            if (sheets.Count == 0)
                return [];
            var places = WhereItIs.Read(context, sheets.Select(x => x.Sheet.InstanceId));
            var data = context.Data;
            var warehouses = data.Query<Warehouse>().Select(w => new { w.Id, w.Name, w.IsDefault, w.IsDeleted }).ToList();
            var main = warehouses.FirstOrDefault(w => w.IsDefault && !w.IsDeleted)?.Name;
            var people = sheets.Select(x => x.Sheet.InitiatorUserId).Distinct().ToList();
            var names = context.Query<User>().Where(u => people.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToList()
                .ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim());
            var moves = new List<ItemMove>();
            foreach (var (sheet, line) in sheets)
            {
                var place = places[sheet.InstanceId];
                if (!place.IsCompleted || place.LastActionId != StockCountProcess.ApproveActionId || line!.Counted is not decimal counted)
                    continue;
                var warehouse = sheet.WarehouseId is Guid id ? warehouses.FirstOrDefault(w => w.Id == id)?.Name ?? sheet.WarehouseName : main;
                var what = line.Book is decimal book
                    ? $"Counted: book {ItemLines.Text(book, unit)}, found {ItemLines.Text(counted, unit)}"
                    : $"Counted: found {ItemLines.Text(counted, unit)}";
                moves.Add(new ItemMove(place.LastActedAt ?? sheet.StartedAt, what, line.Difference, line.Difference, sheet.Number, sheet.InstanceId,
                    warehouse, names.GetValueOrDefault(sheet.InitiatorUserId)));
            }
            return moves;
        }
    }
}
