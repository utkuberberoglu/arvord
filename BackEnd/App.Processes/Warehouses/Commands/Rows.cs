using App.Processes.Inventory;
using App.Processes.StockCount;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Warehouses
{
    public sealed partial class WarehousesProcess
    {
        /// <summary>
        /// The warehouses in use (the default first, then by name) whose name or city holds the search: name, Default (the pill on
        /// the default one), type, address, how many items are kept there (Ready not zero) and its last count's state with its
        /// step and whom it waits for, or its day (and how many lines differed) once approved. Edit opens the dialog on this page;
        /// Count starts a count of the warehouse, its sheet filled with every item kept there.
        /// A row (parent) opens onto that warehouse's counts, newest first, in a table of their own: Count (its number, a link),
        /// Started, Started by, Lines ("8 lines, 3 differ"), Where it is.
        /// </summary>
        [RowAction(typeof(WarehousesProcess), "Edit", Fill = "Warehouse=Id")]
        [RowAction(typeof(StockCountProcess), "Count", Fill = "Warehouse=Place")]
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<WarehousesFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var main = WarehouseStock.DefaultId(data);
            if (request.Arg<Guid?>("parent") is Guid parent)
                return Counts(context, parent, main);

            var search = request.Form.Search?.Trim() ?? "";
            var places = WarehouseStock.InUse(data);
            var addressIds = places.Select(w => w.AddressId).OfType<Guid>().ToList();
            var addresses = data.Query<Address>().Where(a => addressIds.Contains(a.Id)).ToList().ToDictionary(a => a.Id);
            var shown = places
                .Where(w => search == "" || w.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (w.AddressId is Guid at && addresses.TryGetValue(at, out var address) && (address.City ?? "").Contains(search, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            var ids = shown.Select(w => w.Id).ToList();
            var items = data.Query<Stock>().Where(s => ids.Contains(s.WarehouseId) && s.Ready != 0)
                .Select(s => s.WarehouseId)
                .ToList()
                .GroupBy(id => id)
                .ToDictionary(g => g.Key, g => g.Count());
            var last = CountSheets.Latest(context, ids, main);
            var counted = WhereItIs.Read(context, last.Values.Select(s => s.InstanceId));
            var clock = CompanyClock.Of(context);
            return shown.Select(w => new
            {
                w.Id,
                w.Name,
                Default = w.IsDefault ? TradeState.Default.Cell() : null,
                Type = w.TypeName,
                Address = w.AddressId is Guid at && addresses.TryGetValue(at, out var address) ? CompanyRecords.AddressText(address, null) : "",
                Items = items.GetValueOrDefault(w.Id),
                LastCount = last.TryGetValue(w.Id, out var sheet) ? LastCountCell(sheet, counted[sheet.InstanceId], clock) : null,
                HasChildren = true,
                Place = new { w.Id, Text = w.Name }
            }).ToList();
        }

        // A warehouse's counts, newest first, as a table of their own under its row.
        private static object Counts(IFlowContext context, Guid warehouseId, Guid? main)
        {
            // A count made before 2026-11-25 has no warehouse: it counted the default one.
            var sheets = CountSheets.Read(context, warehouseId == main ? null : warehouseId.ToString("D"))
                .Where(s => (s.WarehouseId ?? main) == warehouseId)
                .ToList();
            var counted = WhereItIs.Read(context, sheets.Select(s => s.InstanceId));
            var people = sheets.Select(s => s.InitiatorUserId).Distinct().ToList();
            var names = context.Query<User>().Where(u => people.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToList()
                .ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim());
            var clock = CompanyClock.Of(context);
            return new
            {
                Columns = new[] { "No", "Started", "StartedBy", "Lines", "Where" },
                Labels = new[] { "Count", "Started", "Started by", "Lines", "Where it is" },
                Rows = sheets.Select(s =>
                {
                    var place = counted[s.InstanceId];
                    var state = CountSheets.StateOf(place);
                    return new
                    {
                        Id = s.InstanceId,
                        ProcessNo = s.Number,
                        No = s.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Started = clock.Day(s.StartedAt),
                        StartedBy = names.GetValueOrDefault(s.InitiatorUserId) ?? "",
                        Lines = s.LinesText(state == TradeState.Approved),
                        Where = place.Cell(state)
                    };
                }).ToList(),
                Empty = "No counts yet."
            };
        }

        // The last count in a warehouse's row: while it runs, its step and whom it waits for; once approved, its day (on the
        // company's clock) and how many lines differed.
        private static CellState LastCountCell(CountSheet sheet, ProcessPlace place, CompanyClock clock)
        {
            var state = CountSheets.StateOf(place);
            if (place.IsRunning)
                return place.Cell(state);
            if (state != TradeState.Approved)
                return state.Cell();
            var day = clock.Day(place.LastActedAt ?? sheet.StartedAt);
            return state.Cell(sheet.Differ == 0 ? day : $"{day} · {sheet.Differ} line{(sheet.Differ == 1 ? "" : "s")} differed");
        }
    }
}
