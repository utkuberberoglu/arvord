using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.StockCount
{
    public sealed partial class StockCountProcess
    {
        /// <summary>A count opened from a Stock report row (one item) counts in the default warehouse until another is chosen.</summary>
        [Defaults]
        public void DefaultWarehouse(PageRequest<StockCountFormData> request)
        {
            if (request.Form.Warehouse is not null)
                return;
            var data = request.Context.Data;
            var main = WarehouseStock.DefaultId(data);
            var name = main is Guid id ? data.Query<Warehouse>().Where(w => w.Id == id).Select(w => w.Name).FirstOrDefault() : null;
            if (main is Guid found && name is not null)
                request.Form.Warehouse = new Reference(found, name);
        }

        /// <summary>
        /// While it is counted (the Count step): each line's name, unit, book - its Ready in the warehouse now - and difference
        /// are worked out (what is typed into them is ignored). On the Approve step the sheet is read only, as it was sent.
        /// </summary>
        [FieldStates]
        public void SheetStates(PageRequest<StockCountFormData> request)
        {
            if (request.Context.StepId != CountStepId)
                return;
            request.ComputedColumn<StockCountFormData.LinesRow>(r => r.ItemName);
            request.ComputedColumn<StockCountFormData.LinesRow>(r => r.Unit);
            request.ComputedColumn<StockCountFormData.LinesRow>(r => r.Book);
            request.ComputedColumn<StockCountFormData.LinesRow>(r => r.Difference);
            if (request.Form.Lines is { Count: > 0 } lines)
                WorkOut(request.Context, request.Form.WarehouseId, lines);
        }

        /// <summary>
        /// Each line's name, unit, book (its Ready in this warehouse now, in its unit; none for an unknown item or warehouse) and
        /// difference. The one place the sheet is worked out: the page while it is counted, and Send (the book it is sent with).
        /// </summary>
        public static void WorkOut(IFlowContext context, Guid? warehouseId, List<StockCountFormData.LinesRow> lines)
        {
            var data = context.Data;
            var place = warehouseId is Guid id && data.Query<Warehouse>().Any(w => w.Id == id && !w.IsDeleted) ? id : (Guid?)null;
            var codes = lines.Select(l => l.ItemCode?.Trim()).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
            var items = data.Query<Item>().Where(i => !i.IsDeleted && codes.Contains(i.Code)).ToList()
                .GroupBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var itemIds = items.Values.Select(i => i.Id).ToList();
            var ready = place is Guid counted
                ? data.Query<Stock>().Where(s => s.WarehouseId == counted && itemIds.Contains(s.ItemId)).ToList().ToDictionary(s => s.ItemId, s => s.Ready)
                : new Dictionary<Guid, decimal>();
            foreach (var line in lines)
            {
                var item = items.GetValueOrDefault(line.ItemCode?.Trim() ?? "");
                var unit = item is null ? null : units.GetValueOrDefault(item.UnitOfMeasureId);
                line.ItemName = item?.Name;
                line.Unit = unit?.Code;
                line.Book = item is not null && unit is not null && place is not null ? ItemLines.InUnit(ready.GetValueOrDefault(item.Id), unit) : null;
                line.Difference = item is null ? null : CountRules.DifferenceText(line.Book, line.Counted, unit);
            }
        }
    }
}
