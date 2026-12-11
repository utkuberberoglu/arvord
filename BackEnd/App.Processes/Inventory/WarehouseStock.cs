using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>A warehouse in use as the Warehouses page lists it: its name, its type, whether it is the default, its address.</summary>
    public sealed record WarehouseRow(Guid Id, string Name, Guid TypeId, string TypeName, bool IsDefault, Guid? AddressId);

    /// <summary>How many of an item are Ready in one warehouse.</summary>
    public sealed record WarehouseReady(Guid WarehouseId, string Name, bool IsDefault, decimal Ready);

    /// <summary>
    /// The warehouses and an item's numbers in each, read for the pages (user decision 2026-10-12: numbers per warehouse; no
    /// behaviour by warehouse type). A warehouse's own numbers are its book's: new StockBook(context, warehouseId) -
    /// NumbersOf for some items, Contents for all it holds. Reads only.
    /// </summary>
    public static class WarehouseStock
    {
        /// <summary>The warehouses in use: the default first, then by name.</summary>
        public static List<WarehouseRow> InUse(IProcessData data) =>
            (from w in data.Query<Warehouse>()
             where !w.IsDeleted
             join t in data.Query<WarehouseType>() on w.WarehouseTypeId equals t.Id
             select new { w.Id, w.Name, TypeId = t.Id, TypeName = t.Name, w.IsDefault, w.AddressId })
            .ToList()
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .Select(w => new WarehouseRow(w.Id, w.Name, w.TypeId, w.TypeName, w.IsDefault, w.AddressId))
            .ToList();

        /// <summary>The default warehouse's Id; null when there is none.</summary>
        public static Guid? DefaultId(IProcessData data) =>
            data.Query<Warehouse>().Where(w => w.IsDefault && !w.IsDeleted).Select(w => (Guid?)w.Id).FirstOrDefault();

        /// <summary>
        /// Where items are Ready (item -> each warehouse holding some, the default first, then by name): the Stock report's
        /// "Where" column. itemIds: only these (null: every item). A removed warehouse that still holds some is listed too.
        /// </summary>
        public static Dictionary<Guid, List<WarehouseReady>> ReadyByWarehouse(IProcessData data, IReadOnlyCollection<Guid>? itemIds = null)
        {
            var stock = data.Query<Stock>().Where(s => s.Ready != 0);
            if (itemIds is not null)
            {
                var ids = itemIds.Distinct().ToList();
                stock = stock.Where(s => ids.Contains(s.ItemId));
            }
            var rows = (from s in stock
                        join w in data.Query<Warehouse>() on s.WarehouseId equals w.Id
                        select new { s.ItemId, s.WarehouseId, w.Name, w.IsDefault, s.Ready })
                .ToList();
            return rows
                .GroupBy(r => r.ItemId)
                .ToDictionary(g => g.Key, g => g
                    .OrderByDescending(r => r.IsDefault).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(r => new WarehouseReady(r.WarehouseId, r.Name, r.IsDefault, r.Ready))
                    .ToList());
        }

        /// <summary>The "Where" words: "Main 380 · Production floor 32" (each warehouse's Ready in the item's unit); empty when none.</summary>
        public static string WhereText(IEnumerable<WarehouseReady> places, UnitOfMeasure unit) =>
            string.Join(" · ", places.Where(p => p.Ready != 0).Select(p => p.Name + " " + ItemLines.Text(p.Ready, unit)));
    }
}
