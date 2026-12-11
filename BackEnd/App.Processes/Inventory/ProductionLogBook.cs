using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The one door to the production logs (<see cref="ProductionLog"/>; user decision 2026-10-26): a run starts now, made by
    /// the person acting, with the target of the item's recipe as it is today, and finishes with how many came out good and
    /// how many were scrap. One run of a production's item at a time (EXPERIENCE.md "Produce"): a run starts only while none
    /// is open, under the item's lock, so two people pressing Start run at once never open two. Use it in a production's page
    /// commands or actions: new ProductionLogBook(request.Context); a refused change is a <see cref="StockException"/> whose
    /// message is for the user.
    /// </summary>
    public sealed class ProductionLogBook(IFlowContext context)
    {
        private readonly IProcessData data = context.Data;

        /// <summary>
        /// A run of a production's item starts now (the production must still be open); refused while a run of it is open -
        /// finish that one first.
        /// </summary>
        public ProductionLog Start(Guid productionItemId)
        {
            Gate(productionItemId);
            var item = data.Query<ProductionItem>().FirstOrDefault(i => i.Id == productionItemId)
                ?? throw new StockException("There is no such item in a production.");
            if (!context.Query<WorkflowInstance>().Any(r => r.Id == item.ProductionId && r.Status == ProcessStatus.Running))
                throw new StockException("This production is not open.");
            if (OpenRunOf(productionItemId) is not null)
                throw new StockException("A run is already started: finish it first.");
            var target = data.Query<ItemRecipe>().Where(r => r.Id == item.ItemRecipeId).Select(r => r.StandardSeconds).FirstOrDefault();
            return data.Set<ProductionLog>().Add(new ProductionLog
            {
                ProductionItemId = item.Id,
                UserId = context.Actor.Id,
                StartedAt = context.UtcNow,
                StandardSeconds = target
            });
        }

        /// <summary>A started run finishes now: how many came out good and how many were scrap, in the item's unit.</summary>
        public void Finish(Guid logId, decimal good, decimal scrap)
        {
            var set = data.Set<ProductionLog>();
            var log = set.Where("Id = @id", new { id = logId }).FirstOrDefault()
                ?? throw new StockException("There is no such production log.");
            if (log.EndedAt is not null)
                throw new StockException("This run is already finished.");
            if (good < 0 || scrap < 0)
                throw new StockException("The quantities cannot be negative.");
            var stock = new StockBook(context);
            var item = (from p in data.Query<ProductionItem>()
                        join i in data.Query<Item>() on p.ItemId equals i.Id
                        where p.Id == log.ProductionItemId
                        select i).First();
            var unit = stock.UnitOf(item);
            if (!unit.Takes(good) || !unit.Takes(scrap))
                throw new StockException($"{item.Code} is counted in {unit.Code}; give {unit.Allowed()}.");
            var now = WholeSecond(context.UtcNow);
            if (now <= log.StartedAt)
                throw new StockException("A run must last at least a second.");
            log.EndedAt = now;
            log.Quantity = good;
            log.ScrapQuantity = scrap;
            set.Update(log);
        }

        /// <summary>
        /// The run of a production's item started and not finished yet finishes now (<see cref="Finish"/>); refused when none is
        /// started - start one first.
        /// </summary>
        public void FinishOpen(Guid productionItemId, decimal good, decimal scrap)
        {
            Gate(productionItemId);
            var run = OpenRunOf(productionItemId) ?? throw new StockException("No run is started: start one first.");
            Finish(run.Id, good, scrap);
        }

        /// <summary>The run of a production's item started and not finished yet (one at a time); null when none is.</summary>
        public ProductionLog? OpenRunOf(Guid productionItemId) =>
            data.Query<ProductionLog>().Where(l => l.ProductionItemId == productionItemId && l.EndedAt == null)
                .OrderBy(l => l.StartedAt).FirstOrDefault();

        /// <summary>A production item's runs, the first started first.</summary>
        public List<ProductionLog> RunsOf(Guid productionItemId) =>
            data.Query<ProductionLog>().Where(l => l.ProductionItemId == productionItemId).OrderBy(l => l.StartedAt).ToList();

        // A production item's runs change one at a time: what Start and FinishOpen read is not changed by another before they write.
        private void Gate(Guid productionItemId) => data.Lock($"production-runs:{productionItemId:N}");

        /// <summary>
        /// The runs of these production items still open end now, because the production ended (Done or cancelled): what
        /// they made stays as recorded - nothing, as no count was given. One started this very second has no time and no
        /// count: it is removed (a run must last at least a second).
        /// </summary>
        public void CloseOpen(IEnumerable<Guid> productionItemIds)
        {
            var set = data.Set<ProductionLog>();
            var now = WholeSecond(context.UtcNow);
            foreach (var id in productionItemIds.Distinct())
                foreach (var log in set.Where("ProductionItemId = @item AND EndedAt IS NULL", new { item = id }))
                {
                    if (now <= log.StartedAt)
                    {
                        set.Remove(log.Id);
                        continue;
                    }
                    log.EndedAt = now;
                    set.Update(log);
                }
        }

        // A moment as the table keeps it (whole seconds): the end is compared and stored as it will be, so an end in the
        // run's own second never reaches the table's check (CK_ProductionLog_Ended: it ends after it started).
        private static DateTime WholeSecond(DateTime moment) => moment.AddTicks(-(moment.Ticks % TimeSpan.TicksPerSecond));

        /// <summary>
        /// How many of a production's item go onto the shelf at Done (question 10, the lead's working answer - not yet
        /// confirmed by the owner; change it here only): when its runs counted anything (good or scrap), the good pieces they
        /// logged; when no run counted anything, the whole quantity ordered, as before the runs existed.
        /// </summary>
        public static decimal MadeAtDone(decimal ordered, IEnumerable<ProductionLog> runs)
        {
            var counted = runs.Where(r => r.Quantity > 0 || r.ScrapQuantity > 0).ToList();
            return counted.Count == 0 ? ordered : counted.Sum(r => r.Quantity);
        }
    }
}
