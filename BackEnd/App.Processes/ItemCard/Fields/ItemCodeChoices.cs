using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.ItemCard
{
    public sealed partial class ItemCardProcess
    {
        /// <summary>
        /// "Code": the items with this code or name - the exact code first; a removed item whose code no item in use has
        /// comes too ("Removed from use"), so it can be put back. Choosing one fills the whole card as saved (EXPERIENCE.md
        /// "Item": choosing an existing code fills everything): its name, unit, picture, tracking, reorder levels, barcodes,
        /// other units, tax rate, sale prices, size, recipes, alternates, suppliers, brand, model and documents - and the hidden
        /// Opened item with its Id, so Save knows the card is this item's (RecordForms). What Save writes back is what the card
        /// shows, so nothing is lost unseen (an emptied table clears its rows). The columns the code works out (Ready now, a
        /// part's name...) are not filled here: [FieldStates] sets them.
        /// </summary>
        [Lookup("8c545e4a-50f0-56a8-a190-791f15f5987c")] // the field's Id (TemplateWorkflowFields.Id): "Code"
        public IEnumerable<LookupItem<ItemCardFormData>> ItemCodeChoices(LookupRequest<ItemCardFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var items = data.Query<Item>()
                .Where(i => !i.IsDeleted && (q == "" || i.Code.Contains(q) || i.Name.Contains(q)))
                .OrderBy(i => i.Code == q ? 0 : 1).ThenBy(i => i.Code)
                .Take(ItemChoices.Listed)
                .ToList();
            List<Item> removed = q == "" ? [] : RemovedMatching(data, q);
            var all = items.Concat(removed).ToList();
            if (all.Count == 0)
                return [];
            var card = CardRows.Read(request.Context, all.Select(i => i.Id).ToList());
            return all.Select(item => card.Fill(new LookupItem<ItemCardFormData>(item.Code, item.Code, item.IsDeleted ? "Removed from use" : item.Name), item)).ToList();
        }

        // The removed items matching what is typed whose code no item in use has (the latest removed one per code): they
        // can be opened and put back.
        private static List<Item> RemovedMatching(IProcessData data, string q)
        {
            var gone = data.Query<Item>().Where(i => i.IsDeleted && (i.Code.Contains(q) || i.Name.Contains(q)))
                .OrderBy(i => i.Code).Take(ItemChoices.Listed).ToList();
            if (gone.Count == 0)
                return [];
            var codes = gone.Select(i => i.Code).Distinct().ToList();
            var inUse = data.Query<Item>().Where(i => !i.IsDeleted && codes.Contains(i.Code)).Select(i => i.Code).ToList()
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            return gone.Where(i => !inUse.Contains(i.Code))
                .GroupBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(i => i.UpdatedAt ?? i.CreatedAt).First())
                .ToList();
        }
    }

    /// <summary>
    /// Everything an item card shows of some items as saved, read once for all of them (one query per table), and how it
    /// fills a choice of the card's Code field. The one place the card is read back: the Code lookup.
    /// </summary>
    internal sealed class CardRows
    {
        private Dictionary<Guid, UnitOfMeasure> units = new();
        private Dictionary<Guid, TaxRate> taxRates = new();
        private Dictionary<Guid, string> brands = new();
        private readonly Dictionary<Guid, List<FileRef>> images = new();
        private readonly Dictionary<Guid, List<FileRef>> documents = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.ReorderLevelsRow>> levels = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.BarcodesRow>> barcodes = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.OtherUnitsRow>> otherUnits = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.PricesRow>> prices = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.RecipesRow>> recipes = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.AlternatesRow>> alternates = new();
        private readonly Dictionary<Guid, List<ItemCardFormData.SuppliersRow>> suppliers = new();

        public static CardRows Read(IFlowContext context, IReadOnlyCollection<Guid> itemIds)
        {
            var data = context.Data;
            var ids = itemIds.Distinct().ToList();
            var rows = new CardRows
            {
                units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id),
                brands = data.Query<Brand>().ToList().ToDictionary(b => b.Id, b => b.Name)
            };
            var items = data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList().ToDictionary(i => i.Id);
            // The items' default taxes, one taken out of use too: the card shows it and says so (Card, Taxes.DefaultProblem).
            rows.taxRates = Inventory.Taxes.Of(context, items.Values.Select(i => i.TaxRateId));
            // A quantity of an item with its unit's decimals (an unknown unit: as it is).
            decimal InUnit(Guid itemId, decimal value) =>
                items.TryGetValue(itemId, out var item) && rows.units.TryGetValue(item.UnitOfMeasureId, out var unit)
                    ? ItemLines.InUnit(value, unit) : ItemLines.Shown(value);

            var files = (from f in data.Query<ItemFile>()
                         where ids.Contains(f.ItemId)
                         join u in context.Query<UploadedFile>() on f.FileId equals u.Id
                         orderby f.SortOrder
                         select new { f.ItemId, f.Kind, u.Id, u.FileName })
                .ToList();
            foreach (var f in files)
                Add(f.Kind == ItemFileKind.Document ? rows.documents : rows.images, f.ItemId, new FileRef(f.Id, f.FileName));

            var levels = (from l in data.Query<ItemReorderLevel>()
                          where ids.Contains(l.ItemId)
                          join w in data.Query<Warehouse>() on l.WarehouseId equals w.Id
                          orderby w.Name
                          select new { l.ItemId, w.Name, l.ReorderLevel, l.ReorderQuantity })
                .ToList();
            foreach (var l in levels)
                Add(rows.levels, l.ItemId, new ItemCardFormData.ReorderLevelsRow
                {
                    Warehouse = l.Name,
                    ReorderLevel = InUnit(l.ItemId, l.ReorderLevel),
                    ReorderQuantity = l.ReorderQuantity is decimal quantity ? InUnit(l.ItemId, quantity) : null
                });

            foreach (var b in data.Query<ItemBarcode>().Where(b => ids.Contains(b.ItemId)).OrderBy(b => b.Barcode).ToList())
                Add(rows.barcodes, b.ItemId, new ItemCardFormData.BarcodesRow
                {
                    Barcode = b.Barcode,
                    Unit = b.UnitOfMeasureId is Guid unit && rows.units.TryGetValue(unit, out var other) ? other.Code : null
                });

            foreach (var c in data.Query<ItemUnitConversion>().Where(c => ids.Contains(c.ItemId)).ToList()
                         .Where(c => rows.units.ContainsKey(c.UnitOfMeasureId))
                         .OrderBy(c => rows.units[c.UnitOfMeasureId].Code, StringComparer.OrdinalIgnoreCase))
                Add(rows.otherUnits, c.ItemId, new ItemCardFormData.OtherUnitsRow { Unit = rows.units[c.UnitOfMeasureId].Code, Factor = ItemLines.Shown(c.Factor) });

            // The prices on the price lists in use: a removed list's price is kept (its history) but not shown, as Save keeps it.
            var prices = (from p in data.Query<ItemPrice>()
                          where ids.Contains(p.ItemId)
                          join l in data.Query<PriceList>() on p.PriceListId equals l.Id
                          where !l.IsDeleted
                          orderby l.Name
                          select new { p.ItemId, l.Name, p.UnitPrice })
                .ToList();
            foreach (var p in prices)
                Add(rows.prices, p.ItemId, new ItemCardFormData.PricesRow { PriceList = p.Name, UnitPrice = ItemLines.Shown(p.UnitPrice) });

            // The recipes in use: the default first, then by name; one row per part, or one row for a recipe without parts.
            var made = data.Query<ItemRecipe>().Where(r => ids.Contains(r.ItemId) && !r.IsDeleted).ToList();
            var recipeIds = made.Select(r => r.Id).ToList();
            var lines = (from l in data.Query<ItemRecipeLine>()
                         where recipeIds.Contains(l.ItemRecipeId)
                         join p in data.Query<Item>() on l.ComponentItemId equals p.Id
                         orderby p.Code
                         select new { l.ItemRecipeId, p.Code, l.Quantity, l.ScrapPercent })
                .ToList()
                .ToLookup(l => l.ItemRecipeId);
            foreach (var recipe in made.OrderByDescending(r => r.IsDefault).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
            {
                ItemCardFormData.RecipesRow Row() => new()
                {
                    RecipeName = recipe.Name,
                    IsDefault = recipe.IsDefault,
                    LossPercent = recipe.LossPercent is decimal loss ? ItemLines.Shown(loss) : null,
                    MinutesPerPiece = recipe.StandardSeconds is decimal seconds ? ItemLines.Shown(seconds / 60m) : null
                };
                var parts = lines[recipe.Id].ToList();
                if (parts.Count == 0)
                    Add(rows.recipes, recipe.ItemId, Row());
                foreach (var part in parts)
                {
                    var row = Row();
                    row.PartCode = part.Code;
                    row.PerPiece = ItemLines.Shown(part.Quantity);
                    row.ScrapPercent = part.ScrapPercent is decimal scrap ? ItemLines.Shown(scrap) : null;
                    Add(rows.recipes, recipe.ItemId, row);
                }
            }

            // An item's card lists every item that may go in its place: a row (item, other) - "either way" when it is two-way -
            // or a two-way row (other, item).
            var pairs = data.Query<ItemAlternate>().Where(a => ids.Contains(a.ItemId) || ids.Contains(a.AlternateItemId)).ToList();
            var otherIds = pairs.SelectMany(a => new[] { a.ItemId, a.AlternateItemId }).Distinct().ToList();
            var codes = data.Query<Item>().Where(i => otherIds.Contains(i.Id) && !i.IsDeleted).Select(i => new { i.Id, i.Code }).ToList()
                .ToDictionary(i => i.Id, i => i.Code);
            foreach (var id in ids)
            {
                var shown = new List<(Guid Other, bool EitherWay)>();
                foreach (var pair in pairs)
                    if (pair.ItemId == id)
                        shown.Add((pair.AlternateItemId, pair.IsTwoWay));
                    else if (pair.AlternateItemId == id && pair.IsTwoWay)
                        shown.Add((pair.ItemId, true));
                foreach (var (other, eitherWay) in shown.Where(s => s.Other != id && codes.ContainsKey(s.Other))
                             .OrderBy(s => codes[s.Other], StringComparer.OrdinalIgnoreCase))
                    Add(rows.alternates, id, new ItemCardFormData.AlternatesRow { ItemCode = codes[other], EitherWay = eitherWay });
            }

            var sold = (from s in data.Query<SupplierItem>()
                        where ids.Contains(s.ItemId)
                        join c in data.Query<Company>() on s.CompanyId equals c.Id
                        orderby c.Name
                        select new { s.ItemId, c.Code, s.SupplierCode, s.LeadTimeDays, s.MinOrderQuantity })
                .ToList();
            foreach (var s in sold)
                Add(rows.suppliers, s.ItemId, new ItemCardFormData.SuppliersRow
                {
                    CompanyCode = s.Code,
                    TheirCode = s.SupplierCode,
                    LeadTimeDays = s.LeadTimeDays,
                    MinOrder = s.MinOrderQuantity is decimal least ? InUnit(s.ItemId, least) : null
                });
            return rows;
        }

        /// <summary>The choice with every field of the card filled as the item is saved.</summary>
        public LookupItem<ItemCardFormData> Fill(LookupItem<ItemCardFormData> choice, Item item) => choice
            .Fill(f => f.ItemName, item.Name)
            .Fill(f => f.Unit, units.TryGetValue(item.UnitOfMeasureId, out var unit) ? unit.Code : null)
            .Fill(f => f.ForSale, item.IsForSale)
            .Fill(f => f.Images, Of(images, item.Id))
            .Fill(f => f.Tracking, item.Tracking.ToString())
            .Fill(f => f.LotPrefix, item.LotPrefix)
            .Fill(f => f.ShelfLifeDays, (long?)item.ShelfLifeDays)
            .Fill(f => f.ReorderLevels, Of(levels, item.Id))
            .Fill(f => f.Barcodes, Of(barcodes, item.Id))
            .Fill(f => f.OtherUnits, Of(otherUnits, item.Id))
            .Fill(f => f.TaxRate, Inventory.Taxes.Find(taxRates, item.TaxRateId) is { } tax ? new Reference(tax.Id, tax.Name) : null)
            .Fill(f => f.Prices, Of(prices, item.Id))
            .Fill(f => f.WeightKg, item.WeightKg is decimal kg ? ItemLines.Shown(kg) : null)
            .Fill(f => f.LengthMm, item.LengthMm is decimal length ? ItemLines.Shown(length) : null)
            .Fill(f => f.WidthMm, item.WidthMm is decimal width ? ItemLines.Shown(width) : null)
            .Fill(f => f.HeightMm, item.HeightMm is decimal height ? ItemLines.Shown(height) : null)
            .Fill(f => f.Recipes, Of(recipes, item.Id))
            .Fill(f => f.Alternates, Of(alternates, item.Id))
            .Fill(f => f.Suppliers, Of(suppliers, item.Id))
            .Fill(f => f.Brand, item.BrandId is Guid brand ? brands.GetValueOrDefault(brand) : null)
            .Fill(f => f.Model, item.Model)
            .Fill(f => f.Documents, Of(documents, item.Id))
            .Fill(f => f.RemoveFromUse, item.IsDeleted)
            .Fill(f => f.OpenedItem, RecordForms.Opened(item.Id));

        private static void Add<T>(Dictionary<Guid, List<T>> into, Guid itemId, T row)
        {
            if (!into.TryGetValue(itemId, out var list))
                into[itemId] = list = new List<T>();
            list.Add(row);
        }

        // An item's rows of one table as a fill: a new list each time (an empty one empties the table on the page).
        private static List<T> Of<T>(Dictionary<Guid, List<T>> rows, Guid itemId) => rows.TryGetValue(itemId, out var list) ? list.ToList() : new List<T>();
    }
}
