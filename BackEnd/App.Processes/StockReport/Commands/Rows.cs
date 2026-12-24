using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.StockReport
{
    public sealed partial class StockReportProcess
    {
        /// <summary>
        /// The items as the Find row asks (code or name holds the search; Show: all, for sale, not for sale, low or short), by
        /// code: code, main picture, name, unit, Ready, Embedded, Reserved, Total (= the three) - its warehouses together, or the
        /// chosen warehouse's (every number becomes that warehouse's) - with as many decimals as its unit has; Where (its Ready
        /// per warehouse, "Main 380 · Production floor 32"); and its state (Reordering.StockState): Short when the open sales
        /// need more than is ready (they deliver from the default warehouse), else Low when it is at or below its reorder level
        /// in a warehouse, both amber with their reason under them; quiet when the stock is fine.
        /// A row (parent) opens the item's parts - its default recipe's lines, "· 16 per piece" after the name - with their own
        /// numbers and their own ▸, on down (the one home of an item's structure).
        /// Row buttons: Edit and History in sight, the rest behind the product's "⋯" (the page's buttons-shown="2"): Count (this
        /// item, in the default warehouse), Make (it has a recipe), Order (it has a supplier - Buy with the supplier a reorder
        /// would choose, the item and that supplier's least order), Sell (it is for sale); Order and Sell fill the item's default
        /// tax too (in use: its name and Id, as choosing the item does).
        /// </summary>
        [RowAction(typeof(ItemCard.ItemCardProcess), "Edit", Fill = "ItemCode=Code")]
        [RowAction(typeof(ItemHistory.ItemHistoryProcess), "History", Fill = "Item=Code")]
        [RowAction(typeof(StockCount.StockCountProcess), "Count", Fill = "Lines.ItemCode=Code")]
        [RowAction(typeof(Production.ProductionProcess), "Make", Fill = "ItemCode=Code", When = "HasChildren")]
        [RowAction(typeof(Purchase.PurchaseProcess), "Order", Fill = "Supplier=Supplier;Lines.ItemCode=Code;Lines.Quantity=OrderQuantity;Lines.Tax=Tax;Lines.TaxId=TaxId", When = "HasSupplier")]
        [RowAction(typeof(Sale.SaleProcess), "Sell", Fill = "Lines.ItemCode=Code;Lines.Tax=Tax;Lines.TaxId=TaxId", When = "IsForSale")]
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<StockReportFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var form = request.Form;
            var places = WarehouseStock.InUse(data);
            var chosen = StockRules.IsAll(form.Warehouse) ? null
                : places.FirstOrDefault(w => string.Equals(w.Name, form.Warehouse?.Trim(), StringComparison.OrdinalIgnoreCase));
            var main = WarehouseStock.DefaultId(data);
            // The default recipes' lines (the item made, a part, how many in one piece), read once.
            var lines = (from l in data.Query<ItemRecipeLine>()
                         join r in data.Query<ItemRecipe>() on l.ItemRecipeId equals r.Id
                         where r.IsDefault && !r.IsDeleted
                         select new { Parent = r.ItemId, l.ComponentItemId, l.Quantity })
                .ToList();
            var made = lines.Select(l => l.Parent).ToHashSet();

            // The items listed: a row's parts, or the items the Find row asks for.
            var parent = request.Arg<Guid?>("parent");
            Dictionary<Guid, decimal>? per = null;
            List<Item> items;
            if (parent is Guid opened)
            {
                per = lines.Where(l => l.Parent == opened).GroupBy(l => l.ComponentItemId).ToDictionary(g => g.Key, g => g.First().Quantity);
                var partIds = per.Keys.ToList();
                items = data.Query<Item>().Where(i => partIds.Contains(i.Id)).OrderBy(i => i.Code).ToList();
            }
            else
            {
                var search = form.Search?.Trim() ?? "";
                var query = data.Query<Item>().Where(i => !i.IsDeleted);
                if (search != "")
                    query = query.Where(i => i.Code.Contains(search) || i.Name.Contains(search));
                items = query.OrderBy(i => i.Code).ToList();
            }
            if (items.Count == 0)
                return Array.Empty<object>();
            var ids = items.Select(i => i.Id).ToList();

            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var numbers = chosen is null ? StockBook.Totals(context) : new StockBook(context, chosen.Id).NumbersOf(ids);
            var readyBy = WarehouseStock.ReadyByWarehouse(data, ids);
            var inUse = places.ToDictionary(w => w.Id);
            var levels = data.Query<ItemReorderLevel>().Where(l => ids.Contains(l.ItemId)).ToList()
                .Where(l => inUse.ContainsKey(l.WarehouseId))
                .ToLookup(l => l.ItemId);
            var toDeliver = OrderProgress.ToDeliver(context, Sale.SaleFlow.DeliverStep, ids);
            var onOrder = OrderProgress.OnOrder(context, Purchase.PurchaseFlow.ReceiveStep, ids);
            var offers = SupplierOffers.Read(context, ids);
            var images = (from f in data.Query<ItemFile>()
                          where ids.Contains(f.ItemId) && f.Kind == ItemFileKind.Image
                          join u in context.Query<UploadedFile>() on f.FileId equals u.Id
                          orderby f.SortOrder
                          select new { f.ItemId, u.Id, u.FileName })
                .ToList()
                .GroupBy(f => f.ItemId)
                .ToDictionary(g => g.Key, g => new FileRef(g.First().Id, g.First().FileName));
            var taxes = Inventory.Taxes.InUseById(context);

            var rows = new List<object>();
            foreach (var item in items)
            {
                var unit = units[item.UnitOfMeasureId];
                var s = numbers.GetValueOrDefault(item.Id) ?? new StockNumbers(item.Id, 0, 0, 0); // never in a warehouse: all zero
                var kept = readyBy.GetValueOrDefault(item.Id) ?? [];
                var going = toDeliver.GetValueOrDefault(item.Id);
                var coming = onOrder.GetValueOrDefault(item.Id);
                var state = StateOf(item, unit, s.Ready, kept, levels[item.Id].ToList(), inUse, chosen, main, going, coming);
                if (parent is null && !StockRules.Shows(form.Show, item.IsForSale, state is not null))
                    continue;
                // The supplier a reorder would choose, for its least order (Order fills Buy with it).
                var supplier = offers.Best(item.Id, least => least);
                rows.Add(new
                {
                    item.Id,
                    item.Code,
                    Image = images.GetValueOrDefault(item.Id),
                    Name = per is not null && per.TryGetValue(item.Id, out var quantity) ? $"{item.Name} · {ItemLines.Number(quantity)} per piece" : item.Name,
                    Unit = unit.Code,
                    Ready = ItemLines.Text(s.Ready, unit),
                    Embedded = ItemLines.Text(s.Embedded, unit),
                    Reserved = ItemLines.Text(s.Reserved, unit),
                    Total = ItemLines.Text(s.Total, unit),
                    Where = WarehouseStock.WhereText(chosen is null ? kept : kept.Where(k => k.WarehouseId == chosen.Id), unit),
                    State = state,
                    HasChildren = made.Contains(item.Id),
                    item.IsForSale,
                    HasSupplier = supplier is not null,
                    Supplier = supplier is null ? null : new { Id = supplier.CompanyId, Text = supplier.Name },
                    OrderQuantity = supplier?.MinOrder is decimal least ? ItemLines.InUnit(least, unit) : (decimal?)null,
                    Tax = Inventory.Taxes.Default(taxes, item.TaxRateId)?.Name,
                    TaxId = Inventory.Taxes.Default(taxes, item.TaxRateId)?.Id.ToString()
                });
            }
            return rows;
        }

        // An item's state (null: fine). Every warehouse together: Short when the open sales need more than is ready, else Low when
        // in some warehouse it is at or below its level there. One warehouse: its own Ready and level, Short only in the default
        // one (the sales deliver from it).
        private static CellState? StateOf(Item item, UnitOfMeasure unit, decimal ready, IReadOnlyList<WarehouseReady> kept,
            List<ItemReorderLevel> levels, IReadOnlyDictionary<Guid, WarehouseRow> inUse, WarehouseRow? chosen, Guid? main,
            Outstanding? going, Outstanding? coming)
        {
            var sales = chosen is null || chosen.Id == main ? going : null;
            var waiting = chosen is null || chosen.Id == main ? coming?.Quantity ?? 0 : 0;
            if (Reordering.StockState(ready, null, sales?.Quantity ?? 0, unit) is { } shortOf)
                return shortOf.Cell(StockRules.SalesNeed(sales!.Numbers, sales.Quantity, unit));
            decimal ReadyIn(Guid warehouseId) => kept.FirstOrDefault(k => k.WarehouseId == warehouseId)?.Ready ?? 0;
            var low = levels
                .Where(l => chosen is null || l.WarehouseId == chosen.Id)
                .Where(l => Reordering.StockState(ReadyIn(l.WarehouseId), l.ReorderLevel, 0, unit) is not null)
                .Select(l => (Warehouse: inUse[l.WarehouseId].Name, Level: l.ReorderLevel))
                .OrderBy(l => l.Warehouse, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return low.Count == 0 ? null
                : TradeState.Low.Cell(StockRules.LowDetail(low, named: chosen is null && levels.Count > 1, waiting, unit));
        }
    }
}
