using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>Where an item at or below its reorder level stands: Short (open sales need more than is Ready), Low, or covered by what is On order.</summary>
    public enum ReorderState { Short, Low, OnOrder }

    /// <summary>
    /// One supplier of an item as a reorder sees it: its lead time, its least order, the quantity it would be ordered
    /// (Quantity: the reorder quantity raised to its least order; null without a reorder quantity) and its best valid price
    /// for that quantity (null: none) in the price's currency.
    /// </summary>
    public sealed record SupplierOffer(Guid CompanyId, string Name, int? LeadTimeDays, decimal? MinOrder, decimal? Quantity,
        SupplierPrice? Price, string? CurrencyCode, bool InDefaultCurrency);

    /// <summary>
    /// The suppliers in use of some items and their prices, read once for a list (Reorder suggestions; the Stock report's
    /// Order): each item's offers for a quantity (<see cref="Of"/>) and the one a reorder goes to (<see cref="Best"/>,
    /// <see cref="Reordering.Pick"/>). An offer's price is its best valid price for the quantity (<see cref="SupplierPrices.Best(IEnumerable{SupplierPrice}, decimal, DateTime)"/>)
    /// in whichever currency it has one - the default currency first, then by the currency's code (prices in two currencies
    /// are never compared: no exchange rates). Reads only.
    /// </summary>
    public sealed class SupplierOffers
    {
        private readonly ILookup<Guid, (Guid CompanyId, string Name, int? LeadTimeDays, decimal? MinOrder)> suppliers;
        private readonly ILookup<(Guid ItemId, Guid CompanyId), SupplierPrice> prices;
        private readonly Dictionary<Guid, Currency> currencies;
        private readonly DateTime today;

        private SupplierOffers(ILookup<Guid, (Guid, string, int?, decimal?)> suppliers, ILookup<(Guid, Guid), SupplierPrice> prices,
            Dictionary<Guid, Currency> currencies, DateTime today)
        {
            this.suppliers = suppliers;
            this.prices = prices;
            this.currencies = currencies;
            this.today = today;
        }

        /// <summary>The suppliers in use of these items (their SupplierItem rows) with their prices in use, read once.</summary>
        public static SupplierOffers Read(IFlowContext context, IReadOnlyCollection<Guid> itemIds)
        {
            var data = context.Data;
            var ids = itemIds.Distinct().ToList();
            var links = (from s in data.Query<SupplierItem>()
                         where ids.Contains(s.ItemId)
                         join c in data.Query<Company>() on s.CompanyId equals c.Id
                         where !c.IsDeleted && c.IsSupplier
                         select new { s.ItemId, s.CompanyId, c.Name, s.LeadTimeDays, s.MinOrderQuantity })
                .ToList()
                .ToLookup(s => s.ItemId, s => (s.CompanyId, s.Name, s.LeadTimeDays, MinOrder: s.MinOrderQuantity));
            var priced = links.Count == 0
                ? Enumerable.Empty<SupplierPrice>().ToLookup(p => (p.ItemId, p.CompanyId))
                : data.Query<SupplierPrice>().Where(p => !p.IsDeleted && ids.Contains(p.ItemId)).ToList().ToLookup(p => (p.ItemId, p.CompanyId));
            return new SupplierOffers(links, priced, Currencies.All(data), CompanyClock.TodayOf(context));
        }

        /// <summary>
        /// An item's offers, one per supplier in use: each for the quantity quantityFor gives from that supplier's least order
        /// (null: no quantity - a price for any quantity then counts).
        /// </summary>
        public List<SupplierOffer> Of(Guid itemId, Func<decimal?, decimal?> quantityFor) =>
            suppliers[itemId].Select(s =>
            {
                var quantity = quantityFor(s.MinOrder);
                var price = prices[(itemId, s.CompanyId)]
                    .GroupBy(p => p.CurrencyId)
                    .Select(g => SupplierPrices.Best(g, quantity ?? 0, today))
                    .Where(p => p is not null)
                    .OrderByDescending(p => currencies.GetValueOrDefault(p!.CurrencyId)?.IsDefault == true)
                    .ThenBy(p => currencies.GetValueOrDefault(p!.CurrencyId)?.Code, StringComparer.Ordinal)
                    .ThenBy(p => p!.UnitPrice)
                    .FirstOrDefault();
                var currency = price is null ? null : currencies.GetValueOrDefault(price.CurrencyId);
                return new SupplierOffer(s.CompanyId, s.Name, s.LeadTimeDays, s.MinOrder, quantity, price, currency?.Code, currency?.IsDefault == true);
            }).ToList();

        /// <summary>The supplier a reorder of the item goes to (<see cref="Reordering.Pick"/>); null when it has none.</summary>
        public SupplierOffer? Best(Guid itemId, Func<decimal?, decimal?> quantityFor) => Reordering.Pick(Of(itemId, quantityFor));
    }

    /// <summary>
    /// An item at or below its reorder level in a warehouse (Reorder suggestions): Ready there, OnOrder (open purchases still to
    /// come - they come to the default warehouse, so only its rows count them - with their numbers), Level, ReorderQuantity,
    /// ToDeliver (open sales still to deliver from the default warehouse, with their numbers: they make it Short, they do not
    /// change Suggested), Suggested (null: covered by what is on order, or no reorder quantity - "—"), the supplier chosen
    /// (null: none) and IsMade (its default recipe has lines: Make rather than Order).
    /// </summary>
    public sealed record ReorderSuggestion(Item Item, UnitOfMeasure Unit, Guid WarehouseId, string WarehouseName,
        decimal Ready, decimal OnOrder, IReadOnlyList<long> OnOrderNumbers, decimal Level, decimal? ReorderQuantity,
        decimal ToDeliver, IReadOnlyList<long> SaleNumbers, decimal? Suggested, SupplierOffer? Supplier, bool IsMade,
        ReorderState State)
    {
        /// <summary>How many the open sales miss (0 when Ready covers them).</summary>
        public decimal Short => ToDeliver > Ready ? ToDeliver - Ready : 0;

        /// <summary>Its state word: "Short 2", "Low" or "On order".</summary>
        public TradeState StateWord => State switch
        {
            ReorderState.Short => TradeState.Short(Short, Unit),
            ReorderState.OnOrder => TradeState.OnOrder,
            _ => TradeState.Low
        };
    }

    /// <summary>
    /// Reorder suggestions (user decisions 2026-11-24, Q11): the items whose Ready in a warehouse is at or below their reorder
    /// level there (<see cref="ItemReorderLevel"/>), counting what is already on order (open purchase lines less their
    /// receipts); the suggested quantity is the item's reorder quantity for that warehouse raised to the supplier's least
    /// order; open sales are not counted in it (they only make the state Short). The supplier: the one with a valid price
    /// for its quantity, a price in the default currency before one in another (prices in two currencies are not compared:
    /// no exchange rates), the lowest price, then the shortest lead time, then the name. Short first, then Low, then On
    /// order; then by code. receiveStepId / deliverStepId: the design steps where a purchase is on order and a sale is to
    /// deliver (<see cref="OrderProgress.OnOrder"/>, <see cref="OrderProgress.ToDeliver"/>; the caller knows the designs).
    /// Reads only.
    /// </summary>
    public static class Reordering
    {
        public static List<ReorderSuggestion> Suggestions(IFlowContext context, Guid receiveStepId, Guid deliverStepId)
        {
            var data = context.Data;
            var levels = (from l in data.Query<ItemReorderLevel>()
                          join i in data.Query<Item>() on l.ItemId equals i.Id
                          where !i.IsDeleted
                          join w in data.Query<Warehouse>() on l.WarehouseId equals w.Id
                          where !w.IsDeleted
                          select new { l.ItemId, l.WarehouseId, l.ReorderLevel, l.ReorderQuantity, WarehouseName = w.Name })
                .ToList();
            if (levels.Count == 0)
                return [];
            var itemIds = levels.Select(l => l.ItemId).Distinct().ToList();
            var items = data.Query<Item>().Where(i => itemIds.Contains(i.Id)).ToList().ToDictionary(i => i.Id);
            var main = WarehouseStock.DefaultId(data);
            var ready = data.Query<Stock>().Where(s => itemIds.Contains(s.ItemId)).ToList()
                .ToDictionary(s => (s.ItemId, s.WarehouseId), s => s.Ready);
            var onOrder = OrderProgress.OnOrder(context, receiveStepId, itemIds);
            var toDeliver = OrderProgress.ToDeliver(context, deliverStepId, itemIds);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var made = (from l in data.Query<ItemRecipeLine>()
                        join r in data.Query<ItemRecipe>() on l.ItemRecipeId equals r.Id
                        where r.IsDefault && !r.IsDeleted && itemIds.Contains(r.ItemId)
                        select r.ItemId).Distinct().ToList().ToHashSet();
            var offers = SupplierOffers.Read(context, itemIds);

            var list = new List<ReorderSuggestion>();
            foreach (var row in levels)
            {
                var item = items[row.ItemId];
                var place = row.WarehouseId;
                var here = ready.GetValueOrDefault((item.Id, place));
                if (here > row.ReorderLevel)
                    continue;
                var isMain = place == main;
                var coming = isMain ? onOrder.GetValueOrDefault(item.Id) : null;
                var going = isMain ? toDeliver.GetValueOrDefault(item.Id) : null;
                var state = StateOf(here, row.ReorderLevel, coming?.Quantity ?? 0, going?.Quantity ?? 0);
                var covered = here + (coming?.Quantity ?? 0) > row.ReorderLevel;
                // Each supplier for the quantity it would be ordered (the reorder quantity raised to its least order).
                var supplier = offers.Best(item.Id, least => Suggest(row.ReorderQuantity, least, covered: false));
                list.Add(new ReorderSuggestion(item, units[item.UnitOfMeasureId], place, row.WarehouseName, here,
                    coming?.Quantity ?? 0, coming?.Numbers ?? [], row.ReorderLevel, row.ReorderQuantity,
                    going?.Quantity ?? 0, going?.Numbers ?? [],
                    Suggest(row.ReorderQuantity, supplier?.MinOrder, covered), supplier, made.Contains(item.Id), state));
            }
            return list.OrderBy(s => s.State).ThenBy(s => s.Item.Code, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.WarehouseName).ToList();
        }

        /// <summary>
        /// The quantity to order (Q11): the reorder quantity raised to the supplier's least order; null when what is on order
        /// already covers the level, or when the item has no reorder quantity (the buyer types it).
        /// </summary>
        public static decimal? Suggest(decimal? reorderQuantity, decimal? minOrder, bool covered) =>
            covered || reorderQuantity is not decimal quantity ? null
            : minOrder is decimal least && least > quantity ? least : quantity;

        /// <summary>
        /// An item's state at or below its level: Short when the open sales need more than is Ready (Short wins), On order when
        /// Ready and what is on order together are above the level, Low otherwise.
        /// </summary>
        public static ReorderState StateOf(decimal ready, decimal level, decimal onOrder, decimal toDeliver) =>
            toDeliver > ready ? ReorderState.Short
            : ready + onOrder > level ? ReorderState.OnOrder
            : ReorderState.Low;

        /// <summary>
        /// The supplier a reorder goes to: one with a valid price first; a price in the default currency before one in another,
        /// then by the currency's code (prices are compared only within one currency); the lowest price; the shortest lead
        /// time (none given last); the name. Null when the item has no supplier.
        /// </summary>
        public static SupplierOffer? Pick(IEnumerable<SupplierOffer> offers) =>
            offers.OrderBy(o => o.Price is null)
                .ThenByDescending(o => o.InDefaultCurrency)
                .ThenBy(o => o.CurrencyCode, StringComparer.Ordinal)
                .ThenBy(o => o.Price?.UnitPrice)
                .ThenBy(o => o.LeadTimeDays ?? int.MaxValue)
                .ThenBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

        /// <summary>
        /// An item's stock state for the Stock report: Short (open sales need more than is Ready), else Low (Ready at or below
        /// its level), else none (null: quiet when normal).
        /// </summary>
        public static TradeState? StockState(decimal ready, decimal? level, decimal toDeliver, UnitOfMeasure unit) =>
            toDeliver > ready ? TradeState.Short(toDeliver - ready, unit)
            : level is decimal at && ready <= at ? TradeState.Low
            : null;
    }
}
