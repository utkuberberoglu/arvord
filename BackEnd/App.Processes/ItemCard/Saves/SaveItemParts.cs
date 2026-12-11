using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ItemCard
{
    // The item card's tables as Save writes them: what the table shows is what is kept (a row taken off is removed).
    public sealed partial class ItemCardProcess
    {
        // A number a DECIMAL(19,6) / (18,4) column keeps as it is.
        private static bool FitsDecimals(decimal value, int decimals) => decimal.Round(value, decimals) == value;

        /// <summary>The item's pictures and documents become the lists given, in their order: the first picture is the main one.</summary>
        private static void SaveFiles(IProcessData data, Guid itemId, List<FileRef>? images, List<FileRef>? documents)
        {
            var pictures = (images ?? []).Select(f => f.Id).Distinct().ToList();
            var papers = (documents ?? []).Select(f => f.Id).Distinct().ToList();
            if (pictures.Intersect(papers).Any())
                throw new StockException("A file is both a picture and a document of this item; keep it in one of them.");
            var set = data.Set<ItemFile>();
            var current = set.Where("ItemId = @item", new { item = itemId }).ToList();
            foreach (var row in current.Where(r => !(r.Kind == ItemFileKind.Document ? papers : pictures).Contains(r.FileId)))
                set.Remove(row.Id);
            Write(ItemFileKind.Image, pictures);
            Write(ItemFileKind.Document, papers);

            void Write(ItemFileKind kind, List<Guid> wanted)
            {
                for (var order = 0; order < wanted.Count; order++)
                {
                    var row = current.FirstOrDefault(c => c.FileId == wanted[order] && c.Kind == kind);
                    if (row is null)
                        set.Add(new ItemFile { ItemId = itemId, FileId = wanted[order], Kind = kind, SortOrder = order });
                    else if (row.SortOrder != order)
                    {
                        row.SortOrder = order;
                        set.Update(row);
                    }
                }
            }
        }

        /// <summary>A reorder level per warehouse in use (level 0 or more, quantity more than zero or none), in the item's unit.</summary>
        private static void SaveReorderLevels(IProcessData data, StockBook stock, Item item, List<ItemCardFormData.ReorderLevelsRow>? rows)
        {
            var places = WarehouseStock.InUse(data);
            var wanted = new Dictionary<Guid, (decimal Level, decimal? Quantity)>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var name = row.Warehouse?.Trim() ?? "";
                if (name.Length == 0 && row.ReorderLevel is null && row.ReorderQuantity is null)
                    continue;
                var where = $"Reorder levels, row {number}";
                var place = places.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new StockException(name.Length == 0 ? $"{where}: choose the warehouse." : $"{where}: there is no warehouse \"{name}\" in use.");
                if (wanted.ContainsKey(place.Id))
                    throw new StockException($"{where}: {place.Name} is already on another row; put it on one row.");
                var level = ItemLines.Quantity(stock, item, row.ReorderLevel, where, zeroAllowed: true);
                var quantity = row.ReorderQuantity is null ? (decimal?)null : ItemLines.Quantity(stock, item, row.ReorderQuantity, where);
                wanted[place.Id] = (level, quantity);
            }
            var inUse = places.Select(w => w.Id).ToHashSet();
            var set = data.Set<ItemReorderLevel>();
            var current = set.Where("ItemId = @item", new { item = item.Id }).ToList();
            foreach (var old in current.Where(c => inUse.Contains(c.WarehouseId) && !wanted.ContainsKey(c.WarehouseId)))
                set.Remove(old.Id);
            foreach (var (warehouseId, (level, quantity)) in wanted)
            {
                var row = current.FirstOrDefault(c => c.WarehouseId == warehouseId);
                if (row is null)
                    set.Add(new ItemReorderLevel { ItemId = item.Id, WarehouseId = warehouseId, ReorderLevel = level, ReorderQuantity = quantity });
                else if (row.ReorderLevel != level || row.ReorderQuantity != quantity)
                {
                    row.ReorderLevel = level;
                    row.ReorderQuantity = quantity;
                    set.Update(row);
                }
            }
        }

        /// <summary>
        /// The item's other units (1 box = 12 pcs: box, 12) and its barcodes. A barcode stands for the item's own unit (its unit
        /// left empty) or for one of its other units; a barcode is one item's. Written so a barcode never points to a unit the
        /// item does not have: barcodes taken off first, units added, barcodes changed and added, units taken off last.
        /// </summary>
        private static void SaveUnitsAndBarcodes(IProcessData data, StockBook stock, Item item, List<ItemCardFormData.OtherUnitsRow>? unitRows,
            List<ItemCardFormData.BarcodesRow>? barcodeRows)
        {
            var own = stock.UnitOf(item);
            var units = new Dictionary<Guid, decimal>();
            var number = 0;
            foreach (var row in unitRows ?? [])
            {
                number++;
                var code = row.Unit?.Trim() ?? "";
                if (code.Length == 0 && row.Factor is null)
                    continue;
                var where = $"Other units, row {number}";
                var unit = stock.UnitByCode(code)
                    ?? throw new StockException(code.Length == 0 ? $"{where}: choose the unit." : $"{where}: there is no unit \"{code}\". Use one of: {stock.UnitCodes()}.");
                if (unit.Id == own.Id)
                    throw new StockException($"{where}: {unit.Code} is the item's own unit.");
                if (units.ContainsKey(unit.Id))
                    throw new StockException($"{where}: {unit.Code} is already on another row; put it on one row.");
                if (row.Factor is not decimal factor || factor <= 0 || factor > ItemLines.MaxQuantity || !FitsDecimals(factor, 6))
                    throw new StockException($"{where}: give how many {own.Code} one {unit.Code} is (more than zero, at most 6 decimals).");
                units[unit.Id] = factor;
            }

            var barcodes = new Dictionary<string, Guid?>(StringComparer.OrdinalIgnoreCase);
            number = 0;
            foreach (var row in barcodeRows ?? [])
            {
                number++;
                var text = row.Barcode?.Trim() ?? "";
                var code = row.Unit?.Trim() ?? "";
                if (text.Length == 0 && code.Length == 0)
                    continue;
                var where = $"Barcodes, row {number}";
                if (text.Length == 0)
                    throw new StockException($"{where}: give the barcode.");
                if (text.Length > 50)
                    throw new StockException($"{where}: a barcode is at most 50 characters.");
                if (barcodes.ContainsKey(text))
                    throw new StockException($"{where}: {text} is already on another row.");
                Guid? unitId = null;
                if (code.Length > 0 && !string.Equals(code, own.Code, StringComparison.OrdinalIgnoreCase))
                {
                    var unit = stock.UnitByCode(code);
                    if (unit is null || !units.ContainsKey(unit.Id))
                        throw new StockException($"{where}: {unit?.Code ?? code} is not one of this item's units; add it under Other units first.");
                    unitId = unit.Id;
                }
                var taken = data.Query<ItemBarcode>().Where(b => b.Barcode == text && b.ItemId != item.Id).Select(b => b.ItemId).FirstOrDefault();
                if (taken != Guid.Empty)
                {
                    var other = data.Query<Item>().Where(i => i.Id == taken).Select(i => i.Code + " " + i.Name).FirstOrDefault();
                    throw new StockException($"{where}: {text} is already the barcode of {other}.");
                }
                barcodes[text] = unitId;
            }

            var barcodeSet = data.Set<ItemBarcode>();
            var unitSet = data.Set<ItemUnitConversion>();
            var currentBarcodes = barcodeSet.Where("ItemId = @item", new { item = item.Id }).ToList();
            var currentUnits = unitSet.Where("ItemId = @item", new { item = item.Id }).ToList();
            foreach (var old in currentBarcodes.Where(b => !barcodes.ContainsKey(b.Barcode)))
                barcodeSet.Remove(old.Id);
            foreach (var (unitId, factor) in units)
            {
                var row = currentUnits.FirstOrDefault(u => u.UnitOfMeasureId == unitId);
                if (row is null)
                    unitSet.Add(new ItemUnitConversion { ItemId = item.Id, UnitOfMeasureId = unitId, Factor = factor });
                else if (row.Factor != factor)
                {
                    row.Factor = factor;
                    unitSet.Update(row);
                }
            }
            foreach (var (text, unitId) in barcodes)
            {
                var row = currentBarcodes.FirstOrDefault(b => string.Equals(b.Barcode, text, StringComparison.OrdinalIgnoreCase));
                if (row is null)
                    barcodeSet.Add(new ItemBarcode { ItemId = item.Id, Barcode = text, UnitOfMeasureId = unitId });
                else if (row.UnitOfMeasureId != unitId || row.Barcode != text)
                {
                    row.UnitOfMeasureId = unitId;
                    row.Barcode = text;
                    barcodeSet.Update(row);
                }
            }
            foreach (var old in currentUnits.Where(u => !units.ContainsKey(u.UnitOfMeasureId)))
                unitSet.Remove(old.Id);
        }

        /// <summary>A sale price per price list in use (0 or more, at most 4 decimals), for one of the item's own unit.</summary>
        private static void SavePrices(IProcessData data, Guid itemId, List<ItemCardFormData.PricesRow>? rows)
        {
            var lists = PriceListUse.InUse(data);
            var wanted = new Dictionary<Guid, decimal>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var name = row.PriceList?.Trim() ?? "";
                if (name.Length == 0 && row.UnitPrice is null)
                    continue;
                var where = $"Sale prices, row {number}";
                var list = lists.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new StockException(name.Length == 0 ? $"{where}: choose the price list." : $"{where}: there is no price list \"{name}\" in use.");
                if (wanted.ContainsKey(list.Id))
                    throw new StockException($"{where}: {list.Name} is already on another row; put it on one row.");
                if (row.UnitPrice is not decimal price || price < 0 || price > 99_999_999_999_999m || !FitsDecimals(price, 4))
                    throw new StockException($"{where}: give the unit price (0 or more, at most 4 decimals).");
                wanted[list.Id] = price;
            }
            var inUse = lists.Select(l => l.Id).ToHashSet();
            var set = data.Set<ItemPrice>();
            var current = set.Where("ItemId = @item", new { item = itemId }).ToList();
            foreach (var old in current.Where(c => inUse.Contains(c.PriceListId) && !wanted.ContainsKey(c.PriceListId)))
                set.Remove(old.Id);
            foreach (var (listId, price) in wanted)
            {
                var row = current.FirstOrDefault(c => c.PriceListId == listId);
                if (row is null)
                    set.Add(new ItemPrice { ItemId = itemId, PriceListId = listId, UnitPrice = price });
                else if (row.UnitPrice != price)
                {
                    row.UnitPrice = price;
                    set.Update(row);
                }
            }
        }

        /// <summary>
        /// The item's alternates (AlternateRows.Plan): each item on the table may go in its place, "either way" when it may also go
        /// in theirs. An alternate removed from use is not on the card and keeps its rows.
        /// </summary>
        private static void SaveAlternates(IProcessData data, StockBook stock, Item item, List<ItemCardFormData.AlternatesRow>? rows)
        {
            var shown = new Dictionary<Guid, bool>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var code = row.ItemCode?.Trim() ?? "";
                if (code.Length == 0)
                    continue;
                var where = $"Alternates, row {number}";
                var other = stock.ItemByCode(code) ?? throw new StockException($"{where}: there is no item with the code \"{code}\".");
                if (other.Id == item.Id)
                    throw new StockException($"{where}: an item cannot be its own alternate.");
                if (shown.ContainsKey(other.Id))
                    throw new StockException($"{where}: {other.Code} is already on another row; put it on one row.");
                shown[other.Id] = row.EitherWay == true;
            }
            var set = data.Set<ItemAlternate>();
            var pairs = set.Where("ItemId = @item OR AlternateItemId = @item", new { item = item.Id }).ToList();
            var others = pairs.Select(p => p.ItemId == item.Id ? p.AlternateItemId : p.ItemId).Distinct().ToList();
            var inUse = data.Query<Item>().Where(i => others.Contains(i.Id) && !i.IsDeleted).Select(i => i.Id).ToList().ToHashSet();
            var current = pairs.Where(p => inUse.Contains(p.ItemId == item.Id ? p.AlternateItemId : p.ItemId))
                .Select(p => new AlternateRow(p.Id, p.ItemId, p.AlternateItemId, p.IsTwoWay))
                .ToList();
            var plan = AlternateRows.Plan(item.Id, current, shown);
            foreach (var id in plan.Remove)
                set.Remove(id);
            foreach (var (id, isTwoWay) in plan.Update)
            {
                var row = pairs.First(p => p.Id == id);
                row.IsTwoWay = isTwoWay;
                set.Update(row);
            }
            foreach (var (itemId, alternateId, isTwoWay) in plan.Add)
                set.Add(new ItemAlternate { ItemId = itemId, AlternateItemId = alternateId, IsTwoWay = isTwoWay });
        }

        /// <summary>
        /// The item's suppliers in use: their code for it, how many days it takes to come, the least they sell (in the item's
        /// unit). A supplier taken off the table no longer sells it; a removed company's link is not on the card and stays.
        /// </summary>
        private static void SaveSuppliers(IProcessData data, StockBook stock, Item item, List<ItemCardFormData.SuppliersRow>? rows)
        {
            var wanted = new Dictionary<Guid, (string? Code, int? Days, decimal? Least)>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var code = row.CompanyCode?.Trim() ?? "";
                if (code.Length == 0 && string.IsNullOrWhiteSpace(row.TheirCode) && row.LeadTimeDays is null && row.MinOrder is null)
                    continue;
                var where = $"Suppliers, row {number}";
                if (code.Length == 0)
                    throw new StockException($"{where}: choose the supplier.");
                var supplier = data.Query<Company>().FirstOrDefault(c => !c.IsDeleted && c.IsSupplier && c.Code == code)
                    ?? throw new StockException($"{where}: there is no supplier with the code \"{code}\".");
                if (wanted.ContainsKey(supplier.Id))
                    throw new StockException($"{where}: {supplier.Name} is already on another row; put it on one row.");
                var days = row.LeadTimeDays switch
                {
                    null => (int?)null,
                    < 0 or > int.MaxValue => throw new StockException($"{where}: the lead time is a number of days, 0 or more."),
                    long given => (int)given
                };
                var least = row.MinOrder is null ? (decimal?)null : ItemLines.Quantity(stock, item, row.MinOrder, where);
                wanted[supplier.Id] = (Text(row.TheirCode, 50, $"{where}: their item code"), days, least);
            }
            var set = data.Set<SupplierItem>();
            var current = set.Where("ItemId = @item", new { item = item.Id }).ToList();
            var companies = current.Select(c => c.CompanyId).ToList();
            var suppliers = data.Query<Company>().Where(c => companies.Contains(c.Id) && !c.IsDeleted && c.IsSupplier).Select(c => c.Id).ToList().ToHashSet();
            foreach (var old in current.Where(c => suppliers.Contains(c.CompanyId) && !wanted.ContainsKey(c.CompanyId)))
                set.Remove(old.Id);
            foreach (var (companyId, (code, days, least)) in wanted)
            {
                var row = current.FirstOrDefault(c => c.CompanyId == companyId);
                if (row is null)
                    set.Add(new SupplierItem { CompanyId = companyId, ItemId = item.Id, SupplierCode = code, LeadTimeDays = days, MinOrderQuantity = least });
                else if (row.SupplierCode != code || row.LeadTimeDays != days || row.MinOrderQuantity != least)
                {
                    row.SupplierCode = code;
                    row.LeadTimeDays = days;
                    row.MinOrderQuantity = least;
                    set.Update(row);
                }
            }
        }
    }
}
