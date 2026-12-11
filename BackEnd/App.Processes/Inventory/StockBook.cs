using System.Globalization;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>A change the package cannot make (not enough on the shelf, a run already finished...); the message is for the user.</summary>
    public sealed class StockException(string message) : Exception(message);

    /// <summary>
    /// An item's numbers in a warehouse (or in all of them together): Ready as <see cref="Stock"/> holds it; Embedded (inside
    /// the items still here) and Reserved (the lists of the productions not completed, <see cref="StockBook.ReservedOf"/>)
    /// worked out, not stored. In the item's unit (<see cref="StockBook.UnitOf"/>).
    /// </summary>
    public sealed record StockNumbers(Guid ItemId, decimal Ready, decimal Embedded, decimal Reserved)
    {
        public decimal Total => Ready + Embedded + Reserved;
    }

    /// <summary>
    /// A part a production takes (<see cref="StockBook.PartsFor"/>): ItemId the recipe's part, UsedItemId what goes - the part
    /// or the alternate chosen instead of it -, Quantity how many (scrap and loss in, rounded up to its unit), Ready how many
    /// of what goes are on the shelf now (in the book's warehouse).
    /// </summary>
    public sealed record ProductionPart(Guid ItemId, Guid UsedItemId, decimal Quantity, decimal Ready)
    {
        /// <summary>The recipe's part an alternate goes instead of; null when the part itself goes.</summary>
        public Guid? ReplacesItemId => UsedItemId == ItemId ? null : ItemId;

        /// <summary>How many are missing on the shelf (0 when there are enough).</summary>
        public decimal Short => Quantity > Ready ? Quantity - Ready : 0;
    }

    /// <summary>
    /// One recipe of an item as <see cref="StockBook.SetRecipes"/> saves it: its name (one per item, case does not matter),
    /// whether it is the item's default, its loss % (null: none), the seconds one piece takes (null: not given) and its parts.
    /// </summary>
    public sealed record RecipeSpec(string Name, bool IsDefault, decimal? LossPercent, decimal? StandardSeconds, IReadOnlyList<RecipePartSpec> Parts);

    /// <summary>A part of a recipe as <see cref="StockBook.SetRecipes"/> saves it: the item, how many go into one piece, its scrap % (null: none).</summary>
    public sealed record RecipePartSpec(Guid ItemId, decimal PerPiece, decimal? ScrapPercent);

    /// <summary>
    /// The statuses of a process (WorkflowInstances.Status) the package reads: Running (open), Completed (it ended by its
    /// steps), Cancelled (an administrator cancelled it). A production's parts are set aside while it is Running.
    /// </summary>
    public static class ProcessStatus
    {
        public const string Running = "Running";
        public const string Completed = "Completed";
        public const string Cancelled = "Cancelled";
    }

    /// <summary>
    /// The one door to stock: every change writes the items' numbers (<see cref="Stock"/>), in the call's transaction.
    /// Nothing else writes them, nor the recipes and their lines (<see cref="SetRecipes"/>, <see cref="SetComponents"/>), nor
    /// a production's list, nor the lots (<see cref="ItemLot"/>, born here). A change that would make a number negative
    /// throws <see cref="StockException"/> and nothing is kept. Who did it and when is the process step that called it
    /// (every change is a process's action).
    ///
    /// Only Ready is stored (user decision 2026-10-26, Migrations/0024). An item's Embedded - how many are inside the items
    /// that are still here - is worked out when it is read, from the default recipes and what is here (each parent's Ready,
    /// what is set aside of it and its own Embedded, x the quantity in one of it): a change of a recipe shows at once.
    ///
    /// Recipes (user decision 2026-10-23): an item is made with one of its recipes (<see cref="ItemRecipe"/>), by default its
    /// default one; a part with parts of its own is made from its default recipe. A production is sent with a recipe and
    /// keeps what it was sent for each item - its list (<see cref="ProductionItemPart"/>), on the last level - written once:
    /// a later change of the recipe does not touch it. It is made in one go (<see cref="Produce"/>) or not at all
    /// (<see cref="Cancel"/>, also from the process's [Cancelled] code: <see cref="CancelProduction"/>). What is set aside
    /// for productions is their lists while they are open (ReservedOf). The list takes each recipe line's scrap and the
    /// recipe's loss, rounded up to the part's unit (<see cref="PartsFor"/>); a part may go as one of its alternates.
    ///
    /// Use it in a step's action (or exit) code: new StockBook(request.Context).
    ///
    /// Units (user decision 2026-10-23): every quantity of an item is in its unit of measure (<see cref="UnitOfMeasure"/>)
    /// and may have as many decimals as the unit allows; the forms' tables are checked by <see cref="ItemLines"/>.
    ///
    /// Lots and serials (user decision 2026-10-23): an item followed by Lot or Serial (<see cref="Item.Tracking"/>) gets its
    /// lots when they come into being - received (<see cref="Receive"/>: one lot for what this step received of it) or made
    /// (<see cref="Produce"/>: one lot for the production's item) -, a Serial item one lot per piece. The calling step is the
    /// lot's step; its number and expiry are given here (on receipt with the supplier's lot number and the expiry on the
    /// package, when given). Stock is not kept per lot, and choosing a lot when parts are sent or
    /// goods delivered is not required: a production's list and a delivery say which lot only when one was chosen.
    ///
    /// Warehouses (user decision 2026-10-12): an item's numbers are kept per warehouse and a book works in one - the
    /// one given, or the default one. new StockBook(request.Context) is the default warehouse's book, so with one
    /// warehouse nothing changes. What is inside an item is where the item is: Embedded is worked out per warehouse too.
    /// Purchases, sales and productions carry no warehouse (user decision 2026-10-26): what they set aside is in the default
    /// one. Goods move between warehouses with a stock transfer (<see cref="Transfer"/>).
    /// </summary>
    public sealed class StockBook(IFlowContext context, Guid? warehouseId = null)
    {
        private readonly IProcessData data = context.Data;
        private readonly Dictionary<Guid, List<ItemRecipeLine>> components = new();
        private Dictionary<Guid, UnitOfMeasure>? units;
        private Dictionary<Guid, ItemRecipe>? defaultRecipes;
        private Guid? warehouse = warehouseId;
        private Guid? defaultWarehouse;
        private bool locked;
        private bool placeChecked;

        // ---- Reading ------------------------------------------------------------------------------

        /// <summary>The warehouse this book works in: the one given, or the default one.</summary>
        public Guid WarehouseId => warehouse ??= DefaultWarehouseId;

        private Guid DefaultWarehouseId => defaultWarehouse ??= data.Query<Warehouse>().Where(w => w.IsDefault && !w.IsDeleted).Select(w => (Guid?)w.Id).FirstOrDefault()
            ?? throw new StockException("There is no default warehouse: one warehouse must be the default.");

        /// <summary>An item's numbers in this warehouse (zeros when it has never been here). Reads only.</summary>
        public StockNumbers NumbersOf(Guid itemId) => NumbersOf([itemId])[itemId];

        /// <summary>These items' numbers in this warehouse (zeros for one never here). Reads only.</summary>
        public Dictionary<Guid, StockNumbers> NumbersOf(IReadOnlyCollection<Guid> itemIds)
        {
            var (ready, embedded, reserved) = Here();
            return itemIds.Distinct().ToDictionary(id => id, id => new StockNumbers(id, ready.GetValueOrDefault(id),
                embedded.GetValueOrDefault(id), reserved.GetValueOrDefault(id)));
        }

        /// <summary>
        /// What this warehouse holds (item -> its numbers here): every item with a shelf row here (a zero Ready too: it was
        /// kept here), every item set aside here and every item inside others here. For the Warehouses page and a whole
        /// warehouse's count sheet. Reads only.
        /// </summary>
        public Dictionary<Guid, StockNumbers> Contents()
        {
            var (ready, embedded, reserved) = Here();
            return ready.Keys.Union(reserved.Keys).Union(embedded.Where(e => e.Value != 0).Select(e => e.Key))
                .ToDictionary(id => id, id => new StockNumbers(id, ready.GetValueOrDefault(id), embedded.GetValueOrDefault(id),
                    reserved.GetValueOrDefault(id)));
        }

        // Every item's numbers in this warehouse, read once: Ready as stored, Embedded worked out (parents too: what is
        // inside comes from them), Reserved in the default warehouse only.
        private (Dictionary<Guid, decimal> Ready, Dictionary<Guid, decimal> Embedded, Dictionary<Guid, decimal> Reserved) Here()
        {
            var place = WarehouseId;
            var ready = data.Query<Stock>().Where(s => s.WarehouseId == place).ToList().ToDictionary(s => s.ItemId, s => s.Ready);
            var reserved = place == DefaultWarehouseId ? ReservedOf(context) : new Dictionary<Guid, decimal>();
            return (ready, Embedded(ready, reserved, DefaultLines(data)), reserved);
        }

        /// <summary>
        /// Every item's numbers today, its warehouses together (item -> Ready, Embedded, Reserved added up): what the
        /// reports show. Not stored anywhere.
        /// </summary>
        public static Dictionary<Guid, StockNumbers> Totals(IFlowContext context)
        {
            var data = context.Data;
            var reserved = ReservedOf(context);
            var main = data.Query<Warehouse>().Where(w => w.IsDefault && !w.IsDeleted).Select(w => (Guid?)w.Id).FirstOrDefault();
            var lines = DefaultLines(data);
            var stock = data.Query<Stock>().ToList();
            var ready = new Dictionary<Guid, decimal>();
            var embedded = new Dictionary<Guid, decimal>();
            // Each warehouse by itself: what is inside an item is where the item is; what is set aside is in the default one.
            foreach (var place in stock.Select(s => s.WarehouseId).Append(main ?? Guid.Empty).Where(w => w != Guid.Empty).Distinct())
            {
                var here = stock.Where(s => s.WarehouseId == place).ToDictionary(s => s.ItemId, s => s.Ready);
                foreach (var (id, count) in here)
                    ready[id] = ready.GetValueOrDefault(id) + count;
                foreach (var (id, count) in Embedded(here, place == main ? reserved : new Dictionary<Guid, decimal>(), lines))
                    embedded[id] = embedded.GetValueOrDefault(id) + count;
            }
            return ready.Keys.Union(embedded.Keys).Union(reserved.Keys).ToDictionary(id => id, id => new StockNumbers(id,
                ready.GetValueOrDefault(id), embedded.GetValueOrDefault(id), reserved.GetValueOrDefault(id)));
        }

        /// <summary>
        /// What is set aside for productions now (item -> how many): the lists of the productions whose process is open
        /// (Running). One that ended - Done, its Cancel step, or an administrator's cancel, whose [Cancelled] code gives the
        /// parts back (<see cref="CancelProduction"/>) - sets nothing aside. In the default warehouse. Not stored.
        /// Until 2026-11-24 a cancelled production stayed set aside here (its parts never went back): see the release note.
        /// </summary>
        public static Dictionary<Guid, decimal> ReservedOf(IFlowContext context) =>
            SetAside(context).GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        /// <summary>The Process Nos. of the productions that hold parts set aside now (<see cref="ReservedOf"/>'s), oldest first.</summary>
        public static List<long> ReservingProductions(IFlowContext context) =>
            SetAside(context).Select(x => x.Number).Distinct().Order().ToList();

        // The parts on the lists of the productions whose process is open, with each production's number: what is set aside.
        private static List<(Guid ItemId, decimal Quantity, long Number)> SetAside(IFlowContext context) =>
            (from l in context.Data.Query<ProductionItemPart>()
             join p in context.Data.Query<ProductionItem>() on l.ProductionItemId equals p.Id
             join r in context.Query<WorkflowInstance>() on p.ProductionId equals r.Id
             where r.Status == ProcessStatus.Running
             select new { l.ItemId, l.Quantity, r.RequestNumber })
            .ToList()
            .Select(x => (x.ItemId, x.Quantity, x.RequestNumber))
            .ToList();

        /// <summary>An active item by its code (case does not matter); null when there is none.</summary>
        public Item? ItemByCode(string? code)
        {
            var trimmed = code?.Trim() ?? "";
            return trimmed.Length == 0 ? null : data.Query<Item>().FirstOrDefault(i => !i.IsDeleted && i.Code == trimmed);
        }

        /// <summary>An item's unit of measure: what its quantities are in and how many decimals they may have.</summary>
        public UnitOfMeasure UnitOf(Item item) => Units[item.UnitOfMeasureId];

        /// <summary>A unit in use by its code (case does not matter); null when the code is empty or no unit has it.</summary>
        public UnitOfMeasure? UnitByCode(string? code)
        {
            var trimmed = code?.Trim() ?? "";
            return trimmed.Length == 0 ? null
                : Units.Values.FirstOrDefault(u => !u.IsDeleted && string.Equals(u.Code, trimmed, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The codes of the units in use, in order: what an item may be counted in (for a message).</summary>
        public string UnitCodes() => string.Join(", ", Units.Values.Where(u => !u.IsDeleted).Select(u => u.Code).Order(StringComparer.OrdinalIgnoreCase));

        /// <summary>An item's default recipe; null when it has none (it is not made here).</summary>
        public ItemRecipe? DefaultRecipeOf(Guid itemId) =>
            data.Query<ItemRecipe>().FirstOrDefault(r => r.ItemId == itemId && r.IsDefault && !r.IsDeleted);

        /// <summary>An item's recipes in use, the default first, then by name: what a production may be sent with.</summary>
        public List<ItemRecipe> RecipesOf(Guid itemId) =>
            data.Query<ItemRecipe>().Where(r => r.ItemId == itemId && !r.IsDeleted).ToList()
                .OrderByDescending(r => r.IsDefault).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>
        /// The items in use that may go instead of this one (<see cref="ItemAlternate"/>): the ones its rows name, and the
        /// ones that name it both ways (IsTwoWay); not passed on (A-B and B-C do not make A-C). By code.
        /// </summary>
        public List<Item> AlternatesOf(Guid itemId)
        {
            var ids = data.Query<ItemAlternate>()
                .Where(a => a.ItemId == itemId || (a.AlternateItemId == itemId && a.IsTwoWay))
                .Select(a => new { a.ItemId, a.AlternateItemId })
                .ToList()
                .Select(a => a.ItemId == itemId ? a.AlternateItemId : a.ItemId)
                .ToList();
            return data.Query<Item>().Where(i => ids.Contains(i.Id) && !i.IsDeleted).OrderBy(i => i.Code).ToList();
        }

        /// <summary>
        /// The parts this many of an item take with this recipe, down to the last level - what a production of it is sent
        /// with: each recipe line's quantity with its scrap and its recipe's loss (a part made inside the production is made
        /// from its own default recipe, with that recipe's loss and lines' scrap), the total of each part rounded up to its
        /// unit's decimals (<see cref="PartQuantity"/>). instead: a recipe's part -> the alternate that goes instead of it
        /// (all of it). Each with what is Ready of what goes, in this warehouse. Reads only.
        /// </summary>
        public List<ProductionPart> PartsFor(Guid recipeId, decimal quantity, IReadOnlyDictionary<Guid, Guid>? instead = null)
        {
            var needs = Needs(recipeId, quantity);
            var going = needs.Keys.Select(part => instead?.GetValueOrDefault(part) is Guid other && other != Guid.Empty ? other : part).ToList();
            var place = WarehouseId;
            var ready = data.Query<Stock>().Where(s => s.WarehouseId == place && going.Contains(s.ItemId)).ToList()
                .ToDictionary(s => s.ItemId, s => s.Ready);
            return needs.Select(n =>
            {
                var used = instead?.GetValueOrDefault(n.Key) is Guid other && other != Guid.Empty ? other : n.Key;
                return new ProductionPart(n.Key, used, n.Value, ready.GetValueOrDefault(used));
            }).ToList();
        }

        /// <summary>
        /// How many of a part go in for pieces of the recipe's item: pieces x per piece, grossed up so that what is lost still
        /// leaves enough - the line's scrap (that share of the part taken is wasted) and the recipe's loss (that share of
        /// what is started does not come out good): pieces x perPiece / (1 - scrap%) / (1 - loss%) - and rounded UP to the
        /// part's unit's decimals, once for the whole order (never down: an order must not go short; once, so per-piece
        /// rounding does not pile up - 6 x 16 bolts with 2% scrap is 98, not 6 x 17). A share is 0 or more and below 100.
        /// </summary>
        public static decimal PartQuantity(decimal pieces, decimal perPiece, decimal? scrapPercent, decimal? lossPercent, int decimals) =>
            RoundUp(pieces * perPiece / (Kept(scrapPercent) * Kept(lossPercent)), decimals);

        /// <summary>A quantity rounded up to so many decimals (0.1575 to 3: 0.158; 97.92 to 0: 98).</summary>
        public static decimal RoundUp(decimal value, int decimals)
        {
            var factor = 1m;
            for (var i = 0; i < decimals; i++)
                factor *= 10;
            return decimal.Ceiling(value * factor) / factor;
        }

        // The share of what goes in that is kept when this percentage of it is lost (none given: all of it).
        private static decimal Kept(decimal? lostPercent) => 1m - (lostPercent ?? 0m) / 100m;

        /// <summary>
        /// Whether item is somewhere inside container through these recipe lines (an item -> its parts, every recipe in use),
        /// at any depth: then container cannot be a part of item (a loop). The one loop rule of <see cref="SetRecipes"/> and
        /// <see cref="SetComponents"/>.
        /// </summary>
        public static bool IsInside(Guid item, Guid container, ILookup<Guid, Guid> parts)
        {
            var seen = new HashSet<Guid>();
            bool Inside(Guid id) => seen.Add(id) && parts[id].Any(c => c == item || Inside(c));
            return Inside(container);
        }

        // ---- Changes -------------------------------------------------------------------------------

        /// <summary>
        /// Goods received: onto the shelf; a tracked item's lot (or its serials) is born in the calling step, with the supplier's
        /// lot number on it (supplierLot, null: none) and the expiry on the package (expiresOn, null: today plus the item's shelf
        /// life). Returns the numbers of the lots born, in order (none for an item followed by no lot or serial).
        /// </summary>
        public IReadOnlyList<string> Receive(Guid itemId, decimal quantity, string? supplierLot = null, DateTime? expiresOn = null)
        {
            Positive(quantity);
            Change(itemId, quantity);
            return Born(itemId, quantity, supplierLot, expiresOn);
        }

        /// <summary>Goods delivered: off the shelf; what was inside them leaves too.</summary>
        public void Deliver(Guid itemId, decimal quantity)
        {
            Positive(quantity);
            Change(itemId, -quantity);
        }

        /// <summary>
        /// Parts taken from the shelf for a repair (its process's Id, a <see cref="Repair"/>): off the shelf - what is inside
        /// them leaves too, as in a delivery - and on the repair's list (<see cref="RepairPart"/>; the same part and lot again
        /// adds to its row). lotId: which lot it was - optional; it must be a lot of this item.
        /// </summary>
        public void UseInRepair(Guid repairId, Guid itemId, decimal quantity, Guid? lotId = null)
        {
            Positive(quantity);
            Change(itemId, -quantity);
            var set = data.Set<RepairPart>();
            var row = lotId is Guid lot
                ? set.Where("RepairId = @repair AND ItemId = @item AND ItemLotId = @lot", new { repair = repairId, item = itemId, lot }).FirstOrDefault()
                : set.Where("RepairId = @repair AND ItemId = @item AND ItemLotId IS NULL", new { repair = repairId, item = itemId }).FirstOrDefault();
            if (row is null)
                set.Add(new RepairPart { RepairId = repairId, ItemId = itemId, ItemLotId = lotId, Quantity = quantity });
            else
            {
                row.Quantity += quantity;
                set.Update(row);
            }
        }

        /// <summary>
        /// Goods moved for a stock transfer (its process's Id, a <see cref="StockTransfer"/>, which says from where to where):
        /// off the one warehouse's shelf, onto the other's - what is inside them goes with them -, and on the transfer's lines
        /// (<see cref="StockTransferLine"/>; the same item and lot again adds to its row). lotId: which lot - optional; it must
        /// be a lot of this item.
        /// </summary>
        public void Transfer(Guid transferId, Guid itemId, decimal quantity, Guid? lotId = null)
        {
            Positive(quantity);
            var transfer = data.Query<StockTransfer>().FirstOrDefault(t => t.Id == transferId)
                ?? throw new StockException("There is no such stock transfer.");
            new StockBook(context, transfer.FromWarehouseId).Change(itemId, -quantity);
            new StockBook(context, transfer.ToWarehouseId).Change(itemId, quantity);
            var set = data.Set<StockTransferLine>();
            var row = lotId is Guid lot
                ? set.Where("StockTransferId = @transfer AND ItemId = @item AND ItemLotId = @lot", new { transfer = transferId, item = itemId, lot }).FirstOrDefault()
                : set.Where("StockTransferId = @transfer AND ItemId = @item AND ItemLotId IS NULL", new { transfer = transferId, item = itemId }).FirstOrDefault();
            if (row is null)
                set.Add(new StockTransferLine { StockTransferId = transferId, ItemId = itemId, ItemLotId = lotId, Quantity = quantity });
            else
            {
                row.Quantity += quantity;
                set.Update(row);
            }
        }

        /// <summary>
        /// A production is sent with the recipes' own parts: <see cref="StartProduction(IReadOnlyList{ProductionItem}, IReadOnlyDictionary{Guid, Guid})"/>
        /// with no alternate chosen.
        /// </summary>
        public void StartProduction(IReadOnlyList<ProductionItem> items) => StartProduction(items, new Dictionary<Guid, Guid>());

        /// <summary>
        /// A production is sent: for each of its items the parts its recipe (ItemRecipeId, which the caller sets: the
        /// default or another of the item's recipes in use) takes down to the last level - with scrap and loss, rounded up
        /// (<see cref="PartsFor"/>) - are written as that item's list and leave the shelf (Ready): set aside for it while it
        /// is open. instead: a recipe's part -> one of its alternates (<see cref="AlternatesOf"/>, counted in the same
        /// unit) that goes instead of all of it (the list row says which part it replaces). Not enough of anything refuses
        /// it (all the missing ones in one message). The caller then has the production refused or chooses alternates.
        /// </summary>
        public void StartProduction(IReadOnlyList<ProductionItem> items, IReadOnlyDictionary<Guid, Guid> instead)
        {
            if (items.Count == 0)
                throw new StockException("Give at least one item to make.");
            var lists = new List<(ProductionItem Item, Dictionary<Guid, decimal> Parts)>();
            var parts = new HashSet<Guid>();
            foreach (var item in items)
            {
                Positive(item.Quantity);
                if (!data.Query<ItemRecipe>().Any(r => r.Id == item.ItemRecipeId && r.ItemId == item.ItemId && !r.IsDeleted))
                    throw new StockException($"{Describe(item.ItemId)}: give the recipe it is made with (one of its recipes in use).");
                var list = Needs(item.ItemRecipeId, item.Quantity);
                if (list.Count == 0)
                    throw new StockException($"{Describe(item.ItemId)} has no components; add them on its item card first.");
                lists.Add((item, list));
                parts.UnionWith(list.Keys);
            }
            foreach (var (part, alternate) in instead)
                CheckAlternate(part, alternate, parts);
            if (instead.Where(p => p.Key != p.Value).GroupBy(p => p.Value).FirstOrDefault(g => g.Count() > 1) is { } twice)
                throw new StockException($"{Describe(twice.Key)} is chosen instead of more than one part; choose it for one part only.");

            // What goes: the part, or the alternate chosen instead of it.
            Guid Going(Guid part) => instead.TryGetValue(part, out var alternate) ? alternate : part;
            var needs = new Dictionary<Guid, decimal>();
            foreach (var (_, list) in lists)
                foreach (var (part, need) in list)
                    needs[Going(part)] = needs.GetValueOrDefault(Going(part)) + need;
            var missing = needs.Where(n => Row(n.Key).Ready < n.Value)
                .Select(n => $"{Describe(n.Key)}: {Number(n.Value)} needed, {Number(Row(n.Key).Ready)} Ready")
                .ToList();
            if (missing.Count > 0)
                throw new StockException("Not enough parts for this production. " + string.Join("; ", missing) + ".");
            var sent = data.Set<ProductionItemPart>();
            foreach (var (item, list) in lists)
                foreach (var (part, need) in list)
                    sent.Add(new ProductionItemPart
                    {
                        ProductionItemId = item.Id,
                        ItemId = Going(part),
                        ReplacesItemId = Going(part) == part ? null : part,
                        Quantity = need
                    });
            foreach (var (part, need) in needs)
                Change(part, -need);
        }

        /// <summary>
        /// The production is made: each of its items goes onto the shelf - how many by <see cref="ProductionLogBook.MadeAtDone"/>
        /// (the logged good pieces when runs were counted, else the quantity ordered) - and what is inside it is worked out.
        /// The parts its lists set aside are used up - they left the shelf when it was sent; once the production has ended
        /// they are set aside no more. A tracked item's lot (or a serial per piece) is born in the calling step (its Done).
        /// The runs still open are closed (<see cref="ProductionLogBook.CloseOpen"/>).
        /// </summary>
        public void Produce(IReadOnlyList<ProductionItem> items)
        {
            var runs = new ProductionLogBook(context);
            foreach (var item in items)
            {
                if (!data.Query<ProductionItemPart>().Any(l => l.ProductionItemId == item.Id))
                    throw new StockException($"{Describe(item.ItemId)}: this production has no list of what it was sent.");
                var made = ProductionLogBook.MadeAtDone(item.Quantity, runs.RunsOf(item.Id));
                Change(item.ItemId, made);
                Born(item.ItemId, made);
            }
            runs.CloseOpen(items.Select(i => i.Id));
        }

        /// <summary>
        /// The production is cancelled - its Cancel step, or an administrator's cancel through the process's [Cancelled]
        /// code: nothing is made; what its lists set aside goes back to the shelf (the lists stay, as what was sent), and its
        /// runs still open are closed. Only while it is open: an ended one's parts are not set aside any more.
        /// </summary>
        public void Cancel(IReadOnlyList<ProductionItem> items)
        {
            var productions = items.Select(i => i.ProductionId).Distinct().ToList();
            if (context.Query<WorkflowInstance>().Any(r => productions.Contains(r.Id) && r.Status != ProcessStatus.Running))
                throw new StockException("This production has already ended: its parts are no longer set aside.");
            var ids = items.Select(i => i.Id).ToList();
            foreach (var line in data.Query<ProductionItemPart>().Where(l => ids.Contains(l.ProductionItemId)).ToList())
                Change(line.ItemId, line.Quantity);
            new ProductionLogBook(context).CloseOpen(ids);
        }

        /// <summary>
        /// A production made (Done), by its process's Id: <see cref="Produce"/> with all its items. A process with no
        /// production written yet (never sent) is refused.
        /// </summary>
        public void FinishProduction(Guid productionId)
        {
            var items = data.Query<ProductionItem>().Where(p => p.ProductionId == productionId).ToList();
            if (items.Count == 0)
                throw new StockException("This process has no production.");
            Produce(items);
        }

        /// <summary>
        /// A production cancelled, by its process's Id - for its Cancel step and for the process's [Cancelled] code (an
        /// administrator's cancel): <see cref="Cancel"/> with all its items. A process cancelled before it was sent has
        /// nothing set aside: nothing happens.
        /// </summary>
        public void CancelProduction(Guid productionId)
        {
            var items = data.Query<ProductionItem>().Where(p => p.ProductionId == productionId).ToList();
            if (items.Count > 0)
                Cancel(items);
        }

        /// <summary>A count: the shelf holds this many now (whatever moved since the sheet was sent is wiped: prefer <see cref="CountFrom"/>).</summary>
        public void Count(Guid itemId, decimal counted)
        {
            if (counted < 0)
                throw new StockException("A count cannot be negative.");
            var difference = counted - Row(itemId).Ready;
            if (difference != 0)
                Change(itemId, difference);
        }

        /// <summary>
        /// A count against the book as it was when the sheet was made: book is the Ready the sheet showed (the count's process
        /// keeps it on its form), counted what was found. Only the difference (<see cref="CountDifference"/>) is applied to
        /// the shelf now, so what moved in or out between the sheet and its approval stays counted once. Returns the
        /// difference applied. A difference that would take more than the shelf holds now is refused: count it again.
        /// </summary>
        public decimal CountFrom(Guid itemId, decimal book, decimal counted)
        {
            if (counted < 0 || book < 0)
                throw new StockException("A count cannot be negative.");
            var difference = CountDifference(book, counted);
            if (difference == 0)
                return 0;
            var now = Row(itemId).Ready;
            if (now + difference < 0)
                throw new StockException($"{Describe(itemId)}: the count takes {Number(-difference)} off, but only {Number(now)} is on the shelf now; count it again.");
            Change(itemId, difference);
            return difference;
        }

        /// <summary>What a count changes: counted less the book of the sheet (+ found more, - found less).</summary>
        public static decimal CountDifference(decimal book, decimal counted) => counted - book;

        /// <summary>A new item's numbers row in this warehouse (all zero).</summary>
        public void AddItem(Guid itemId) => Row(itemId);

        /// <summary>
        /// An item's default recipe's lines, replaced as a whole (component -> quantity per piece); the recipe "Main" is made
        /// when the item has none. A loop (an item inside itself through any of its recipes, at any depth) is refused. The
        /// productions keep what they were sent; Embedded is worked out from the lines, so it follows them at once.
        /// </summary>
        public void SetComponents(Guid parentId, IReadOnlyDictionary<Guid, decimal> parts)
        {
            WriteGate();
            foreach (var (componentId, quantity) in parts)
                if (quantity <= 0)
                    throw new StockException($"{Describe(componentId)}: the quantity must be more than zero.");
            NoLoop(parentId, parts.Keys);
            var recipe = DefaultRecipeOf(parentId)
                ?? data.Set<ItemRecipe>().Add(new ItemRecipe { ItemId = parentId, Name = "Main", IsDefault = true });
            var set = data.Set<ItemRecipeLine>();
            var current = set.Where("ItemRecipeId = @recipe", new { recipe = recipe.Id }).ToList();
            foreach (var old in current)
                if (!parts.TryGetValue(old.ComponentItemId, out var quantity))
                    set.Remove(old.Id);
                else if (old.Quantity != quantity)
                {
                    old.Quantity = quantity; // the row as read: an update writes every column, so the line keeps the rest (ScrapPercent...)
                    set.Update(old);
                }
            var kept = current.Select(c => c.ComponentItemId).ToHashSet();
            foreach (var (componentId, quantity) in parts.Where(p => !kept.Contains(p.Key)))
                set.Add(new ItemRecipeLine { ItemRecipeId = recipe.Id, ComponentItemId = componentId, Quantity = quantity });
            components.Clear();
        }

        /// <summary>
        /// An item's recipes replaced as a whole (the Item card's Recipes; user decision 2026-10-23): several, exactly one the
        /// default; each with its loss %, the seconds a piece takes and its parts (per piece more than zero, a part once per
        /// recipe). A recipe is matched by its name (case does not matter): one no longer given is removed from use - the
        /// productions sent with it keep pointing to it -, a new name adds one; each recipe's lines become its parts (a line
        /// changed is updated as it was read, so its other columns stay). A part may not be the item, nor anything the item is
        /// already inside through any recipe in use, at any depth (<see cref="IsInside"/>, the one loop rule). The default
        /// changes before the others are written, so at most one is ever in use. Embedded follows at once.
        /// </summary>
        public void SetRecipes(Guid itemId, IReadOnlyList<RecipeSpec> recipes)
        {
            WriteGate();
            if (recipes.Count > 0 && recipes.Count(r => r.IsDefault) != 1)
                throw new StockException($"{Describe(itemId)}: give the item exactly one default recipe.");
            if (recipes.GroupBy(r => r.Name.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
                throw new StockException($"{Describe(itemId)} has two recipes called {twice.Key}; give each recipe its own name.");
            foreach (var recipe in recipes)
            {
                if (recipe.Parts.GroupBy(p => p.ItemId).FirstOrDefault(g => g.Count() > 1) is { } same)
                    throw new StockException($"{Describe(same.Key)} is in the recipe {recipe.Name} twice; put it on one line.");
                if (recipe.Parts.FirstOrDefault(p => p.PerPiece <= 0) is { } none)
                    throw new StockException($"{Describe(none.ItemId)}: the quantity must be more than zero.");
            }
            NoLoop(itemId, recipes.SelectMany(r => r.Parts).Select(p => p.ItemId));

            var set = data.Set<ItemRecipe>();
            var current = set.Where("ItemId = @item", new { item = itemId }).Where(r => !r.IsDeleted).ToList();
            var wanted = recipes.ToDictionary(r => r.Name.Trim(), StringComparer.OrdinalIgnoreCase);
            // No longer given: removed from use. A default no more: first, so one default at most is ever in use.
            foreach (var old in current.Where(r => !wanted.ContainsKey(r.Name)))
            {
                old.IsDeleted = true;
                set.Update(old);
            }
            foreach (var old in current.Where(r => r.IsDefault && wanted.TryGetValue(r.Name, out var spec) && !spec.IsDefault))
            {
                old.IsDefault = false;
                set.Update(old);
            }
            // Each recipe, the default last.
            foreach (var spec in recipes.OrderBy(r => r.IsDefault))
            {
                var name = spec.Name.Trim();
                var recipe = current.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
                if (recipe is null)
                    recipe = set.Add(new ItemRecipe { ItemId = itemId, Name = name, IsDefault = spec.IsDefault, LossPercent = spec.LossPercent, StandardSeconds = spec.StandardSeconds });
                else if (recipe.Name != name || recipe.IsDefault != spec.IsDefault || recipe.LossPercent != spec.LossPercent || recipe.StandardSeconds != spec.StandardSeconds)
                {
                    recipe.Name = name;
                    recipe.IsDefault = spec.IsDefault;
                    recipe.LossPercent = spec.LossPercent;
                    recipe.StandardSeconds = spec.StandardSeconds;
                    set.Update(recipe);
                }
                SetLines(recipe.Id, spec.Parts);
            }
            components.Clear();
            defaultRecipes = null;
        }

        // ---- Inside ---------------------------------------------------------------------------------

        // Changes an item's shelf (Ready) in this book's warehouse; never below zero. What is inside it follows, worked out.
        private void Change(Guid itemId, decimal delta)
        {
            if (delta == 0)
                return;
            var row = Row(itemId);
            row.Ready += delta;
            if (row.Ready < 0)
                throw new StockException($"Not enough {Describe(itemId)} on the shelf: {Number(row.Ready - delta)} there, {Number(-delta)} asked.");
            data.Set<Stock>().Update(row);
        }

        // How many of each item are inside the items here (item -> how many): over its parents in the default recipes, the
        // parent here - its Ready, what is set aside of it and what of it is inside others here - x the quantity in one of it.
        // The recipes have no loop (SetComponents refuses one).
        private static Dictionary<Guid, decimal> Embedded(IReadOnlyDictionary<Guid, decimal> ready, IReadOnlyDictionary<Guid, decimal> reserved,
            List<(Guid Parent, Guid Component, decimal Quantity)> lines)
        {
            var parents = lines.ToLookup(l => l.Component);
            var inside = new Dictionary<Guid, decimal>();
            decimal Inside(Guid id)
            {
                if (inside.TryGetValue(id, out var known))
                    return known;
                return inside[id] = parents[id].Sum(l => (ready.GetValueOrDefault(l.Parent) + reserved.GetValueOrDefault(l.Parent) + Inside(l.Parent)) * l.Quantity);
            }
            foreach (var id in lines.Select(l => l.Component).Distinct())
                Inside(id);
            return inside;
        }

        /// <summary>
        /// Takes the stock's lock now (a change takes it anyway, at its first write), for a check that another process must
        /// not change before this one writes - which serial numbers have left already. In an action handler only (where data
        /// is written): it waits for any other process changing stock and holds until this call ends. The process's own lock
        /// comes first (the engine takes it at the call's start), then this one.
        /// </summary>
        public void Hold() => WriteGate();

        // Stock changes one at a time across every process: what one reads is not changed by another before it writes.
        private void WriteGate()
        {
            if (locked)
                return;
            data.Lock("inventory:stock");
            locked = true;
        }

        // The item's row in this book's warehouse; made (all zero) the first time the item is touched here. Only in a
        // warehouse that is there and in use.
        private Stock Row(Guid itemId)
        {
            WriteGate();
            UsablePlace();
            var set = data.Set<Stock>();
            var row = set.Where("ItemId = @item AND WarehouseId = @warehouse", new { item = itemId, warehouse = WarehouseId }).FirstOrDefault();
            return row ?? set.Add(new Stock { ItemId = itemId, WarehouseId = WarehouseId });
        }

        // Stock is changed only in a warehouse that is there and in use (checked once per book): a removed one keeps its
        // history, nothing new goes in or out of it.
        private void UsablePlace()
        {
            if (placeChecked)
                return;
            var place = WarehouseId;
            var found = data.Query<Warehouse>().Where(w => w.Id == place).Select(w => new { w.Name, w.IsDeleted }).FirstOrDefault()
                ?? throw new StockException("There is no such warehouse.");
            if (found.IsDeleted)
                throw new StockException($"{found.Name} is removed from use; choose another warehouse.");
            placeChecked = true;
        }

        // The parts a production of this many takes with this recipe (part -> how many), as PartsFor says: scrap and loss in,
        // each part's total rounded up to its unit once. Each path down the recipes keeps what goes in (top) and the share
        // kept (bottom) apart and divides once at its end, so a quantity that comes out whole stays whole.
        private Dictionary<Guid, decimal> Needs(Guid recipeId, decimal quantity)
        {
            var recipe = data.Query<ItemRecipe>().FirstOrDefault(r => r.Id == recipeId)
                ?? throw new StockException("There is no such recipe.");
            var exact = new Dictionary<Guid, decimal>();
            void Explode(IEnumerable<ItemRecipeLine> lines, decimal top, decimal bottom)
            {
                foreach (var line in lines)
                {
                    var need = top * line.Quantity;
                    var kept = bottom * Kept(line.ScrapPercent);
                    var below = ComponentsOf(line.ComponentItemId);
                    if (below.Count > 0) // made inside the production, from its default recipe (with that recipe's loss)
                        Explode(below, need, kept * Kept(DefaultRecipes.GetValueOrDefault(line.ComponentItemId)?.LossPercent));
                    else
                        exact[line.ComponentItemId] = exact.GetValueOrDefault(line.ComponentItemId) + need / kept;
                }
            }
            Explode(data.Query<ItemRecipeLine>().Where(l => l.ItemRecipeId == recipeId).ToList(), quantity, Kept(recipe.LossPercent));
            var ids = exact.Keys.ToList();
            var unitOf = data.Query<Item>().Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.UnitOfMeasureId }).ToList()
                .ToDictionary(i => i.Id, i => Units[i.UnitOfMeasureId].Decimals);
            return exact.ToDictionary(e => e.Key, e => RoundUp(e.Value, unitOf.GetValueOrDefault(e.Key)));
        }

        // An alternate chosen for a part of this production: the part is on its list, the alternate may go instead of it
        // (AlternatesOf), is counted in the same unit (no unit is converted) and goes for no other part.
        private void CheckAlternate(Guid part, Guid alternate, IReadOnlySet<Guid> parts)
        {
            if (!parts.Contains(part))
                throw new StockException($"{Describe(part)} is not a part of this production; nothing goes instead of it.");
            if (part == alternate)
                return;
            if (!AlternatesOf(part).Any(a => a.Id == alternate))
                throw new StockException($"{Describe(alternate)} is not an alternate of {Describe(part)}; choose one of its alternates.");
            var items = data.Query<Item>().Where(i => i.Id == part || i.Id == alternate).ToList();
            var original = items.First(i => i.Id == part);
            var other = items.First(i => i.Id == alternate);
            if (original.UnitOfMeasureId != other.UnitOfMeasureId)
                throw new StockException($"{other.Code} is counted in {Units[other.UnitOfMeasureId].Code} and {original.Code} in {Units[original.UnitOfMeasureId].Code}; an alternate must be counted in the same unit.");
            if (parts.Contains(alternate))
                throw new StockException($"{other.Code} is already a part of this production; choose another alternate for {original.Code}.");
        }

        // Every default recipe in use, by the item it makes (one per item), read once.
        private Dictionary<Guid, ItemRecipe> DefaultRecipes => defaultRecipes ??=
            data.Query<ItemRecipe>().Where(r => r.IsDefault && !r.IsDeleted).ToList().ToDictionary(r => r.ItemId);

        // The lines of an item's default recipe (none when it is not made here).
        private List<ItemRecipeLine> ComponentsOf(Guid itemId)
        {
            if (!components.TryGetValue(itemId, out var list))
                components[itemId] = list = (from l in data.Query<ItemRecipeLine>()
                                             join r in data.Query<ItemRecipe>() on l.ItemRecipeId equals r.Id
                                             where r.ItemId == itemId && r.IsDefault && !r.IsDeleted
                                             select l).ToList();
            return list;
        }

        // Every unit, deleted or not (an item keeps the one it has), read once.
        private Dictionary<Guid, UnitOfMeasure> Units => units ??= data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);

        // Every default recipe's lines, with the item they make.
        private static List<(Guid Parent, Guid Component, decimal Quantity)> DefaultLines(IProcessData data) =>
            (from l in data.Query<ItemRecipeLine>()
             join r in data.Query<ItemRecipe>() on l.ItemRecipeId equals r.Id
             where r.IsDefault && !r.IsDeleted
             select new { r.ItemId, l.ComponentItemId, l.Quantity })
            .ToList()
            .Select(x => (x.ItemId, x.ComponentItemId, x.Quantity))
            .ToList();

        // These parts may go into the item: none is the item, none has the item inside it already, through any recipe in use
        // (read once), at any depth (IsInside).
        private void NoLoop(Guid itemId, IEnumerable<Guid> partIds)
        {
            var parts = partIds.Distinct().ToList();
            if (parts.Contains(itemId))
                throw new StockException($"{Describe(itemId)} cannot be a part of itself.");
            if (parts.Count == 0)
                return;
            var lines = (from l in data.Query<ItemRecipeLine>()
                         join r in data.Query<ItemRecipe>() on l.ItemRecipeId equals r.Id
                         where !r.IsDeleted
                         select new { r.ItemId, l.ComponentItemId })
                .ToList()
                .ToLookup(x => x.ItemId, x => x.ComponentItemId);
            foreach (var part in parts)
                if (IsInside(itemId, part, lines))
                    throw new StockException($"{Describe(part)} cannot be a part of {Describe(itemId)}: {Describe(itemId)} is already inside it.");
        }

        // A recipe's lines become these parts: one no longer given is removed, a changed one updated as it was read (an update
        // writes every column), a new one added.
        private void SetLines(Guid recipeId, IReadOnlyList<RecipePartSpec> parts)
        {
            var set = data.Set<ItemRecipeLine>();
            var current = set.Where("ItemRecipeId = @recipe", new { recipe = recipeId }).ToList();
            foreach (var old in current.Where(l => parts.All(p => p.ItemId != l.ComponentItemId)))
                set.Remove(old.Id);
            foreach (var part in parts)
            {
                var line = current.FirstOrDefault(l => l.ComponentItemId == part.ItemId);
                if (line is null)
                    set.Add(new ItemRecipeLine { ItemRecipeId = recipeId, ComponentItemId = part.ItemId, Quantity = part.PerPiece, ScrapPercent = part.ScrapPercent });
                else if (line.Quantity != part.PerPiece || line.ScrapPercent != part.ScrapPercent)
                {
                    line.Quantity = part.PerPiece;
                    line.ScrapPercent = part.ScrapPercent;
                    set.Update(line);
                }
            }
        }

        // A tracked item's lots born now, in the calling step: one for this many (Lot), or one per piece (Serial: whole pieces
        // only), with the supplier's number when one is given. Expiry: the one given, else today plus the item's shelf life
        // (none without one). An untracked item has no lots, nor does nothing (a production whose runs gave no good piece).
        // Returns their numbers.
        private List<string> Born(Guid itemId, decimal quantity, string? supplierNumber = null, DateTime? expiresOn = null)
        {
            if (quantity <= 0)
                return [];
            var item = data.Query<Item>().First(i => i.Id == itemId);
            if (item.Tracking == ItemTracking.None)
                return [];
            var serial = item.Tracking == ItemTracking.Serial;
            if (serial && quantity != decimal.Truncate(quantity))
                throw new StockException($"{item.Code} {item.Name} has a serial number per piece: give whole pieces.");
            var expires = expiresOn?.Date ?? (item.ShelfLifeDays is int days ? context.UtcNow.Date.AddDays(days) : (DateTime?)null);
            var supplier = string.IsNullOrWhiteSpace(supplierNumber) ? null : supplierNumber.Trim();
            var lots = data.Set<ItemLot>();
            var numbers = LotNumbers(item, serial ? (int)quantity : 1);
            foreach (var number in numbers)
                lots.Add(new ItemLot
                {
                    ItemId = item.Id,
                    Number = number,
                    SupplierNumber = supplier,
                    Quantity = serial ? 1m : quantity,
                    ExpiresOn = expires,
                    WorkflowStepId = context.RunStepId
                });
            return numbers;
        }

        // The next numbers for an item's lots: its prefix (or its code and "-") and a running number of seven digits after the
        // largest one with that prefix - cards with the same prefix share the counter, which is not stored. Unique across every
        // item (UQ_ItemLot_Number); under the stock lock, so two steps never take the same one.
        private List<string> LotNumbers(Item item, int count)
        {
            WriteGate();
            var prefix = string.IsNullOrWhiteSpace(item.LotPrefix) ? item.Code + "-" : item.LotPrefix.Trim();
            var taken = data.Query<ItemLot>().Where(l => l.Number.StartsWith(prefix))
                .OrderByDescending(l => l.Number.Length).ThenByDescending(l => l.Number)
                .Select(l => l.Number).Take(20).ToList();
            long last = 0; // the largest running number: the longest, then the highest, that is digits after the prefix
            foreach (var number in taken)
                if (long.TryParse(number.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out last))
                    break;
            return Enumerable.Range(1, count).Select(n => prefix + (last + n).ToString("D7", CultureInfo.InvariantCulture)).ToList();
        }

        private string Describe(Guid itemId) =>
            data.Query<Item>().Where(i => i.Id == itemId).Select(i => i.Code + " " + i.Name).FirstOrDefault() ?? "An item";

        private static void Positive(decimal quantity)
        {
            if (quantity <= 0)
                throw new StockException("The quantity must be more than zero.");
        }

        private static string Number(decimal value) => ItemLines.Number(value);
    }
}
