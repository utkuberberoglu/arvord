using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    /// <summary>
    /// A part of an order as checked: the recipe's part, its unit, how many the order needs of it (scrap and loss in) and how
    /// many of it are Ready; what goes (the part, or the alternate chosen instead of it) and how many of that are missing; the
    /// part's alternates that may go instead of it here; the problem of the alternate typed for it when that does not hold.
    /// </summary>
    public sealed record CheckedPart(Item Part, UnitOfMeasure Unit, decimal Needed, decimal Ready, Item Going, decimal Short,
        IReadOnlyList<Item> Alternates, string? ChoiceProblem)
    {
        /// <summary>An alternate goes instead of the part.</summary>
        public bool IsReplaced => Going.Id != Part.Id;

        /// <summary>Its state on the order (ProductionRules.PartState).</summary>
        public string? State => ProductionRules.PartState(Short, IsReplaced, Alternates.Count > 0, ChoiceProblem, Unit);
    }

    /// <summary>A fact that helps choose how many to make: a label over its value ("Ready now", "4 pcs").</summary>
    public sealed record OrderFact(string Label, string Value);

    /// <summary>
    /// What an order would take, read from its form as typed (the Order step) - the one reading the page rules, the page's
    /// commands, the lookups and Send share: the item by its code; its recipe - the one chosen, its default when none is;
    /// the quantity; the alternates chosen that hold (an alternate of that part, in its unit, not a part of the order
    /// itself, for one part only); each part with what is Ready of it and of what goes instead (StockBook.PartsFor: scrap
    /// and loss in, rounded up once for the order). Problem: why it cannot be sent as it is, a sentence for the person -
    /// the item, the recipe or the quantity, then an alternate chosen that does not hold (ChoiceProblem), then what is
    /// short; null when it can be sent, or before an item is given. Reads only; StockBook.StartProduction checks it all again
    /// when the order is sent.
    /// </summary>
    public sealed class OrderCheck
    {
        private OrderCheck()
        {
        }

        public Item? Item { get; private init; }
        public UnitOfMeasure? Unit { get; private init; }
        public ItemRecipe? Recipe { get; private init; }
        /// <summary>The quantity, checked against the item's unit; null while it is not given or not right.</summary>
        public decimal? Quantity { get; private init; }
        /// <summary>The parts, by code.</summary>
        public IReadOnlyList<CheckedPart> Parts { get; private init; } = [];
        /// <summary>A recipe's part -> the alternate that goes instead of it (the choices that hold).</summary>
        public IReadOnlyDictionary<Guid, Guid> Instead { get; private init; } = new Dictionary<Guid, Guid>();
        /// <summary>Why an alternate chosen cannot go as chosen (a sentence); null when every choice holds.</summary>
        public string? ChoiceProblem { get; private init; }
        public string? Problem { get; private init; }

        public static OrderCheck Of(IFlowContext context, ProductionFormData form)
        {
            var code = form.ItemCode?.Trim() ?? "";
            if (code.Length == 0)
                return new OrderCheck();
            try
            {
                return Read(context, form, code);
            }
            catch (StockException problem) // e.g. no default warehouse: said, never thrown at the page
            {
                return new OrderCheck { Problem = problem.Message };
            }
        }

        private static OrderCheck Read(IFlowContext context, ProductionFormData form, string code)
        {
            var stock = new StockBook(context);
            var item = stock.ItemByCode(code);
            if (item is null)
                return new OrderCheck { Problem = $"There is no item with the code \"{code}\"; choose the item from the list." };
            var unit = stock.UnitOf(item);
            var recipes = stock.RecipesOf(item.Id); // the default first
            if (recipes.Count == 0)
                return new OrderCheck { Item = item, Unit = unit, Problem = $"{item.Code} {item.Name} has no recipe; add one on its item card first." };
            var recipe = form.RecipeId is Guid chosen ? recipes.FirstOrDefault(r => r.Id == chosen) : recipes[0];
            if (recipe is null)
                return new OrderCheck { Item = item, Unit = unit, Problem = $"Recipe: choose one of the recipes of {item.Code}." };
            if (form.Quantity is null)
                return new OrderCheck { Item = item, Unit = unit, Recipe = recipe };
            decimal quantity;
            try
            {
                quantity = ItemLines.Quantity(stock, item, form.Quantity, "Quantity");
            }
            catch (StockException wrongQuantity)
            {
                return new OrderCheck { Item = item, Unit = unit, Recipe = recipe, Problem = wrongQuantity.Message };
            }

            var data = context.Data;
            var own = stock.PartsFor(recipe.Id, quantity);
            var ids = own.Select(p => p.ItemId).ToList();
            var items = data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList().ToDictionary(i => i.Id);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            // What may go instead of a part here: its alternates in use, counted in its unit (no unit is converted), that are
            // not a part of this order themselves.
            var alternates = ids.ToDictionary(id => id, id => (IReadOnlyList<Item>)stock.AlternatesOf(id)
                .Where(a => a.UnitOfMeasureId == items[id].UnitOfMeasureId && !ids.Contains(a.Id)).ToList());

            // The rows' codes as the items have them (a code typed in another case names its item by its own code).
            var typed = (form.Instead ?? []).Select(r => (r.Part, r.UseInstead)).ToList();
            var named = ItemLines.ByCode(data, typed.SelectMany(r => new[] { r.Part, r.UseInstead }));
            string? Stored(string? code) => code?.Trim() is { Length: > 0 } trimmed && named.TryGetValue(trimmed, out var known) ? known.Code : code;
            var (chosenCodes, choiceProblem) = ProductionRules.ChosenAlternates(typed.Select(r => (Stored(r.Part), Stored(r.UseInstead))));
            var byCode = ids.GroupBy(id => items[id].Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var instead = new Dictionary<Guid, Guid>();
            var wrong = new Dictionary<Guid, string>();
            foreach (var (partCode, alternateCode) in chosenCodes)
            {
                if (!byCode.TryGetValue(partCode, out var partId))
                {
                    choiceProblem ??= $"Alternates chosen: {partCode} is not a part of this order; take its row away.";
                    continue;
                }
                var alternate = alternates[partId].FirstOrDefault(a => string.Equals(a.Code, alternateCode, StringComparison.OrdinalIgnoreCase));
                if (alternate is null)
                {
                    wrong[partId] = $"{alternateCode} is not one of its alternates";
                    choiceProblem ??= $"Alternates chosen: {alternateCode} cannot go instead of {items[partId].Code}; choose one of its alternates.";
                    continue;
                }
                if (instead.ContainsValue(alternate.Id))
                {
                    wrong[partId] = $"{alternate.Code} goes instead of another part";
                    choiceProblem ??= $"Alternates chosen: {alternate.Code} is chosen for more than one part; choose it for one part only.";
                    continue;
                }
                instead[partId] = alternate.Id;
            }

            var going = instead.Count == 0 ? own : stock.PartsFor(recipe.Id, quantity, instead);
            var parts = own
                .Select(p =>
                {
                    var part = items[p.ItemId];
                    var goes = going.First(g => g.ItemId == p.ItemId);
                    var what = goes.UsedItemId == part.Id ? part : alternates[part.Id].First(a => a.Id == goes.UsedItemId);
                    return new CheckedPart(part, units[part.UnitOfMeasureId], p.Quantity, p.Ready, what, goes.Short, alternates[part.Id],
                        wrong.GetValueOrDefault(part.Id));
                })
                .OrderBy(p => p.Part.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var shortParts = parts.Where(p => p.Short > 0).ToList();
            var problem = choiceProblem ?? ProductionRules.ShortSentence(
                shortParts.Select(p => (p.Going.Name, ItemLines.Text(p.Short, p.Unit, withUnit: true))).ToList(),
                shortParts.Any(p => p.Alternates.Count > 0));
            return new OrderCheck
            {
                Item = item,
                Unit = unit,
                Recipe = recipe,
                Quantity = quantity,
                Parts = parts,
                Instead = instead,
                ChoiceProblem = choiceProblem,
                Problem = problem
            };
        }

        /// <summary>"Parts it will take" as the page shows it: each part's code, name, unit, needed, Ready and state.</summary>
        public List<ProductionFormData.PartsRow> PartRows() =>
            Parts.Select(p => new ProductionFormData.PartsRow
            {
                Code = p.Part.Code,
                Part = p.Part.Name,
                Unit = p.Unit.Code,
                Needed = ItemLines.InUnit(p.Needed, p.Unit),
                Ready = ItemLines.InUnit(p.Ready, p.Unit),
                State = p.State
            }).ToList();

        /// <summary>
        /// The facts that help choose how many (under the order's fields): Ready now (every warehouse together), the reorder
        /// level in the default warehouse - where a production puts what it makes - and what the open sales still have to
        /// deliver, with their numbers. A fact that has nothing to say is left out; none before an item is chosen.
        /// </summary>
        public List<OrderFact> Facts(IFlowContext context)
        {
            if (Item is not { } item || Unit is not { } unit)
                return [];
            var data = context.Data;
            var ready = WarehouseStock.ReadyByWarehouse(data, [item.Id]).GetValueOrDefault(item.Id)?.Sum(w => w.Ready) ?? 0m;
            var facts = new List<OrderFact> { new("Ready now", ItemLines.Text(ready, unit, withUnit: true)) };
            if (WarehouseStock.DefaultId(data) is Guid main
                && data.Query<ItemReorderLevel>().Where(l => l.ItemId == item.Id && l.WarehouseId == main).Select(l => l.ReorderLevel).ToList() is [var level, ..])
                facts.Add(new OrderFact("Reorder level", ItemLines.Text(level, unit, withUnit: true)));
            if (OrderProgress.ToDeliver(context, Sale.SaleFlow.DeliverStep, [item.Id]).GetValueOrDefault(item.Id) is { Quantity: > 0 } sales)
                facts.Add(new OrderFact("Open sales need", $"{ItemLines.Text(sales.Quantity, unit, withUnit: true)} ({(sales.Numbers.Count == 1 ? "sale" : "sales")} {string.Join(", ", sales.Numbers)})"));
            return facts;
        }
    }
}
