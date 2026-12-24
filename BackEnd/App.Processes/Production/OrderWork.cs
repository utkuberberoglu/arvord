using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Production
{
    /// <summary>
    /// A production order once it was sent (its Production step), read once: the item it makes - one per order, its
    /// ProductionItem - and its unit, its runs (ProductionLogBook.RunsOf, the first started first) and the parts it took
    /// when it was sent (ProductionItemPart, fixed then). The page rules, the page's commands and the step's actions read the
    /// same. Reads only.
    /// </summary>
    public sealed class OrderWork
    {
        private readonly IFlowContext context;

        private OrderWork(IFlowContext context, ProductionItem made, Item item, UnitOfMeasure unit, List<ProductionLog> runs)
        {
            this.context = context;
            Made = made;
            Item = item;
            Unit = unit;
            Runs = runs;
        }

        /// <summary>The production's item: what it makes, with which recipe and how many were ordered.</summary>
        public ProductionItem Made { get; }
        public Item Item { get; }
        public UnitOfMeasure Unit { get; }
        public IReadOnlyList<ProductionLog> Runs { get; }

        /// <summary>The run started and not finished yet (one at a time); null when none is.</summary>
        public ProductionLog? OpenRun => Runs.FirstOrDefault(r => r.EndedAt is null);

        /// <summary>The good pieces the runs logged so far.</summary>
        public decimal Good => Runs.Sum(r => r.Quantity);

        public decimal Scrap => Runs.Sum(r => r.ScrapQuantity);

        /// <summary>What Done would put on the shelf now - the module's rule (ProductionLogBook.MadeAtDone), not repeated here.</summary>
        public decimal MadeAtDone => ProductionLogBook.MadeAtDone(Made.Quantity, Runs);

        /// <summary>This process's order; null before it was sent (no production yet).</summary>
        public static OrderWork? Read(IFlowContext context)
        {
            var instance = context.InstanceId;
            if (instance == Guid.Empty)
                return null;
            var data = context.Data;
            var made = data.Query<ProductionItem>().Where(p => p.ProductionId == instance).ToList().FirstOrDefault();
            if (made is null)
                return null;
            var item = data.Query<Item>().Where(i => i.Id == made.ItemId).ToList().First();
            var unit = data.Query<UnitOfMeasure>().Where(u => u.Id == item.UnitOfMeasureId).ToList().First();
            return new OrderWork(context, made, item, unit, new ProductionLogBook(context).RunsOf(made.Id));
        }

        /// <summary>
        /// The runs as the page's Runs table shows them: number, started and finished on the company's clock ("Running" while
        /// it runs), by whom, good and scrap (none while it runs), performance and quality (ProductionRules).
        /// </summary>
        public List<ProductionFormData.RunsRow> RunRows(CompanyClock clock)
        {
            var people = Runs.Select(r => r.UserId).Distinct().ToList();
            var names = people.Count == 0
                ? new Dictionary<Guid, string>()
                : context.Query<User>().Where(u => people.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToList()
                    .ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim());
            return Runs.Select((run, i) => new ProductionFormData.RunsRow
            {
                No = i + 1,
                Started = clock.Moment(run.StartedAt),
                Finished = run.EndedAt is DateTime end ? clock.Moment(end) : TradeState.Running.Text,
                By = names.GetValueOrDefault(run.UserId),
                Good = run.EndedAt is null ? null : ItemLines.InUnit(run.Quantity, Unit),
                Scrap = run.EndedAt is null ? null : ItemLines.InUnit(run.ScrapQuantity, Unit),
                Performance = ProductionRules.Performance([run]),
                Quality = ProductionRules.Quality([run])
            }).ToList();
        }

        /// <summary>
        /// "Parts taken for this order" (the order's structure, fixed when it was sent): each part that went - the recipe's,
        /// or the alternate that went in place of it - with its unit, how many, the part it went in place of, and its lot
        /// when one was chosen ("—" when none was). By code.
        /// </summary>
        public List<ProductionFormData.TakenRow> TakenRows()
        {
            var data = context.Data;
            var made = Made.Id;
            var lines = data.Query<ProductionItemPart>().Where(l => l.ProductionItemId == made).ToList();
            var ids = lines.Select(l => l.ItemId).Concat(lines.Where(l => l.ReplacesItemId != null).Select(l => l.ReplacesItemId!.Value)).Distinct().ToList();
            var items = ids.Count == 0 ? new Dictionary<Guid, Item>() : data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList().ToDictionary(i => i.Id);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var lotIds = lines.Where(l => l.ItemLotId != null).Select(l => l.ItemLotId!.Value).Distinct().ToList();
            var lots = lotIds.Count == 0
                ? new Dictionary<Guid, string>()
                : data.Query<ItemLot>().Where(l => lotIds.Contains(l.Id)).ToList().ToDictionary(l => l.Id, l => l.Number);
            return lines
                .Select(l =>
                {
                    var part = items[l.ItemId];
                    var unit = units[part.UnitOfMeasureId];
                    return new ProductionFormData.TakenRow
                    {
                        Code = part.Code,
                        Part = part.Name,
                        Unit = unit.Code,
                        Quantity = ItemLines.InUnit(l.Quantity, unit),
                        InPlaceOf = l.ReplacesItemId is Guid replaced && items.TryGetValue(replaced, out var was) ? was.Code : null,
                        Lot = l.ItemLotId is Guid lot && lots.TryGetValue(lot, out var number) ? number : "—"
                    };
                })
                .OrderBy(r => r.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
