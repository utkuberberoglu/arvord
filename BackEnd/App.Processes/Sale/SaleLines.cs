using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    /// <summary>A Sale line as checked: its item and unit, how many, at what price, its discount % and its tax (empty: none), its row (from 1).</summary>
    public sealed record SaleOrderLine(Item Item, UnitOfMeasure Unit, decimal Quantity, decimal UnitPrice, decimal? DiscountPercent,
        TaxRate? Tax, int Row)
    {
        /// <summary>The line as money reads it (<see cref="Money"/>).</summary>
        public DocumentLine Document => new(Quantity, UnitPrice, DiscountPercent, Tax);
    }

    /// <summary>What one delivery row sends now: the order line it is for, how many leave, the serial numbers chosen (none: not chosen), its row.</summary>
    public sealed record DeliveryLine(Item Item, UnitOfMeasure Unit, LineProgress Line, decimal Quantity, IReadOnlyList<ItemLot> Serials, int Row);

    /// <summary>
    /// Sale's two tables read the one way every rule of the process needs them: the order's lines (Lines) - the worked-out cells
    /// filled as the person types (<see cref="Work"/>: name, unit, a unit price from the customer's price list while it is
    /// empty, the amount, what is Ready and "Short N" when the shelf cannot cover it; a line's tax is chosen, by its Id -
    /// <see cref="LineTaxes"/>) and the lines checked (<see cref="Read"/>) - and the delivery rows (Delivered): the order's
    /// lines with what went of each so far, Delivered now filled with what remains as far as Ready goes (<see cref="RowsFor"/>,
    /// <see cref="WorkDelivered"/>), and what leaves now with its serial numbers, checked (<see cref="ReadDeliveries"/>). The
    /// checks throw a <see cref="StockException"/> whose message is for the person.
    /// </summary>
    public static class SaleLines
    {
        /// <summary>The longest customer's order number a sale keeps (Sale.ExternalReference).</summary>
        public const int ReferenceLength = 100;

        /// <summary>The largest unit price a line keeps (SaleLine.UnitPrice, DECIMAL(18,4)).</summary>
        public const decimal MaxUnitPrice = 99_999_999_999_999.9999m;

        // ---- The order's lines ------------------------------------------------------------------------

        /// <summary>
        /// The worked-out cells of every line, as typed so far (never refuses: a row it cannot read is left without them): the
        /// item's name and unit; the customer's price-list price while the unit price is empty (<see cref="SalePrices.For"/>);
        /// the amount before tax in the currency's decimals; what is Ready in the default warehouse, and "Short N" when the
        /// quantity is more than that - a warning only, it stops nothing. The tax is never filled here - choosing the item fills
        /// its default once (<see cref="ItemChoices"/>), so a Tax emptied afterwards stays empty and means no tax -; only its
        /// hidden Id follows what Tax shows (<see cref="LineTaxes.IdFor"/>).
        /// </summary>
        public static void Work(IFlowContext context, SaleFormData form)
        {
            var rows = form.Lines;
            if (rows is null || rows.Count == 0)
                return;
            var data = context.Data;
            var items = ItemLines.ByCode(data, rows.Select(r => r.ItemCode));
            var ids = items.Values.Select(i => i.Id).ToList();
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var taxes = Inventory.Taxes.ForSale(context, rows.Select(r => r.TaxId));
            var currency = Currencies.ByCode(data, form.Currency);
            var prices = SalePrices.For(data, form.CustomerId, form.Currency, ids);
            var ready = ReadyNow(data, ids);
            foreach (var row in rows)
            {
                row.TaxId = taxes.IdFor(row.Tax, row.TaxId);
                if (row.ItemCode?.Trim() is not { Length: > 0 } code || !items.TryGetValue(code, out var item)
                    || !units.TryGetValue(item.UnitOfMeasureId, out var unit))
                {
                    row.ItemName = null;
                    row.Unit = null;
                    row.Amount = null;
                    row.Ready = null;
                    row.State = null;
                    continue;
                }
                row.ItemName = item.Name;
                row.Unit = unit.Code;
                if (row.UnitPrice is null && prices.TryGetValue(item.Id, out var listed))
                    row.UnitPrice = listed;
                row.Amount = row.Quantity is decimal quantity && row.UnitPrice is decimal price && currency is not null
                    ? Money.Line(new DocumentLine(quantity, price, row.DiscountPercent), currency).Net
                    : null;
                var onShelf = ready.GetValueOrDefault(item.Id);
                row.Ready = ItemLines.InUnit(onShelf, unit);
                row.State = ShortText(row.Quantity, onShelf, unit);
            }
        }

        /// <summary>
        /// The lines checked, with the sale's currency: at least one among the rows given (an empty table is refused by the
        /// steps, where Lines is required); each an item in use and for sale, once, with a quantity its
        /// unit takes (<see cref="ItemLines.Read{TRow}"/>), a unit price (0 or more, at most 4 decimals), a discount between 0
        /// and 100 (at most 2 decimals) and a tax chosen from the list or none (<see cref="LineTaxes.Read"/>). Empty rows are
        /// left out. A line the shelf cannot cover is not refused.
        /// </summary>
        public static (List<SaleOrderLine> Lines, Currency Currency) Read(IFlowContext context, SaleFormData form)
        {
            var data = context.Data;
            var currency = Currencies.ByCode(data, form.Currency)
                ?? throw new StockException($"Currency: choose one of {Currencies.Codes(data)}.");
            var stock = new StockBook(context);
            var taxes = Inventory.Taxes.ForSale(context, (form.Lines ?? []).Select(r => r.TaxId));
            var lines = new List<SaleOrderLine>();
            foreach (var (item, quantity, number) in ItemLines.Read(stock, form.Lines, r => r.ItemCode, r => r.Quantity, "Lines"))
            {
                var row = form.Lines![number - 1];
                var where = $"Lines, row {number}";
                if (!item.IsForSale)
                    throw new StockException($"{where}: {item.Code} {item.Name} is not for sale; choose an item that is.");
                if (row.UnitPrice is not decimal price)
                    throw new StockException($"{where}: give the unit price of {item.Code}.");
                if (price < 0)
                    throw new StockException($"{where}: the unit price cannot be below zero.");
                if (price > MaxUnitPrice)
                    throw new StockException($"{where}: the unit price is too large.");
                if (decimal.Round(price, 4) != price)
                    throw new StockException($"{where}: give the unit price with at most 4 decimals.");
                if (!IsPercent(row.DiscountPercent))
                    throw new StockException($"{where}: give a discount from 0 to 100%, with at most 2 decimals.");
                var tax = taxes.Read(row.Tax, row.TaxId, where);
                lines.Add(new SaleOrderLine(item, stock.UnitOf(item), quantity, price, row.DiscountPercent, tax, number));
            }
            // An empty table is the design's to refuse (Lines is required on the Quote and Order steps: one message, the
            // product's); rows with neither an item nor a quantity in them are no line either, and only this can say so.
            if (lines.Count == 0 && form.Lines is { Count: > 0 })
                throw new StockException("Lines: give at least one line with an item and a quantity.");
            return (lines, currency);
        }

        // ---- The delivery rows -----------------------------------------------------------------------

        /// <summary>
        /// The delivery table as the Deliver step opens (each time: a Deliver part's return reads what remains then): one row
        /// per line of the order, in the order's own order, with its name, unit, ordered, delivered so far, remaining, what is
        /// Ready and its state (<see cref="OrderProgress.OfSale"/>), and Delivered now filled with what remains as far as Ready
        /// goes (<see cref="LeavingNow"/>) - a whole delivery is one press, a short one a change of the rows that differ; a row
        /// emptied is nothing leaving for that line (<see cref="ReadDeliveries"/>).
        /// </summary>
        public static List<SaleFormData.DeliveredRow> RowsFor(IFlowContext context, SaleFormData form)
        {
            var data = context.Data;
            var progress = OrderProgress.OfSale(data, context.InstanceId);
            var ids = progress.Select(p => p.ItemId).ToList();
            var items = data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList().ToDictionary(i => i.Id);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var ready = ReadyNow(data, ids);
            var typed = (form.Lines ?? []).Select(l => l.ItemCode?.Trim() ?? "").ToList();
            int Place(Item item)
            {
                var at = typed.FindIndex(c => string.Equals(c, item.Code, StringComparison.OrdinalIgnoreCase));
                return at < 0 ? int.MaxValue : at;
            }
            return progress
                .Where(p => items.ContainsKey(p.ItemId) && units.ContainsKey(items[p.ItemId].UnitOfMeasureId))
                .OrderBy(p => Place(items[p.ItemId]))
                .ThenBy(p => items[p.ItemId].Code, StringComparer.OrdinalIgnoreCase)
                .Select(p =>
                {
                    var item = items[p.ItemId];
                    var unit = units[item.UnitOfMeasureId];
                    var onShelf = ready.GetValueOrDefault(item.Id);
                    var row = new SaleFormData.DeliveredRow { ItemCode = item.Code, Quantity = LeavingNow(p.Remaining, onShelf, unit) };
                    Numbers(row, item, unit, p, onShelf);
                    return row;
                })
                .ToList();
        }

        /// <summary>The worked-out cells of the delivery rows (name, unit, ordered, delivered so far, remaining, Ready, state), from the order's lines.</summary>
        public static void WorkDelivered(IFlowContext context, SaleFormData form)
        {
            var rows = form.Delivered;
            if (rows is null || rows.Count == 0)
                return;
            var data = context.Data;
            var (progress, items) = OrderItems(data, context.InstanceId);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var ready = ReadyNow(data, progress.Keys.ToList());
            foreach (var row in rows)
            {
                var code = row.ItemCode?.Trim() ?? "";
                if (code.Length > 0 && items.TryGetValue(code, out var item) && progress.TryGetValue(item.Id, out var line)
                    && units.TryGetValue(item.UnitOfMeasureId, out var unit))
                    Numbers(row, item, unit, line, ready.GetValueOrDefault(item.Id));
                else
                {
                    row.ItemName = null;
                    row.Unit = null;
                    row.Ordered = null;
                    row.DeliveredBefore = null;
                    row.Remaining = null;
                    row.Ready = null;
                    row.State = code.Length == 0 ? null : $"{code} is not on this order";
                }
            }
        }

        /// <summary>
        /// What leaves now, checked: rows with nothing typed in them are left out; each one with a quantity is a line of this
        /// order, once, in a quantity its unit takes; serial numbers only for an item with a serial number per piece, at most one
        /// per piece, each a serial of that item that has not left yet (choosing them is not required). More than remains is
        /// taken (the page warns, nothing refuses it); the shelf is the stock book's to guard.
        /// </summary>
        public static List<DeliveryLine> ReadDeliveries(IFlowContext context, SaleFormData form)
        {
            var data = context.Data;
            var (progress, items) = OrderItems(data, context.InstanceId);
            var stock = new StockBook(context);
            var lines = new List<DeliveryLine>();
            var number = 0;
            foreach (var row in form.Delivered ?? [])
            {
                number++;
                var serials = Serials(row.SerialNumbers);
                var code = row.ItemCode?.Trim() ?? "";
                if (row.Quantity is null or 0m && serials.Count == 0)
                    continue; // nothing of it leaves now
                var where = $"Delivery, row {number}";
                if (!items.TryGetValue(code, out var item) || !progress.TryGetValue(item.Id, out var line))
                    throw new StockException($"{where}: {(code.Length == 0 ? "choose the item" : code + " is not on this order")}.");
                if (row.Quantity is null or 0m)
                    throw new StockException($"{where}: give how many of {item.Code} leave now (Delivered now).");
                var quantity = ItemLines.Quantity(stock, item, row.Quantity, where);
                if (lines.FirstOrDefault(l => l.Item.Id == item.Id) is { } same)
                    throw new StockException($"{where}: {item.Code} is already on row {same.Row}; put it on one row.");
                lines.Add(new DeliveryLine(item, stock.UnitOf(item), line, quantity, SerialsOf(data, item, quantity, serials, where), number));
            }
            return lines;
        }

        // ---- The pure rules (no data: the tests read them) ----------------------------------------------

        /// <summary>
        /// What a delivery row's Delivered now starts with: what remains of its line, never more than is Ready on the shelf, in
        /// the unit's decimals; empty when nothing remains or nothing is ready.
        /// </summary>
        public static decimal? LeavingNow(decimal remaining, decimal ready, UnitOfMeasure unit) =>
            Math.Min(remaining, ready) is var leaving && leaving > 0m ? ItemLines.InUnit(leaving, unit) : null;

        /// <summary>"Short N" when the quantity asked is more than what is Ready (in the item's unit); null when the shelf covers it or nothing is asked.</summary>
        public static string? ShortText(decimal? quantity, decimal ready, UnitOfMeasure unit) =>
            quantity is decimal asked && asked > ready ? TradeState.Short(asked - Math.Max(ready, 0m), unit).Text : null;

        /// <summary>
        /// A delivery line's state: Delivered once nothing remains, In part once some went, else Ordered; then what to look at -
        /// "Short N" when Ready cannot cover what remains, "N more than ordered" when what leaves now takes it past the order.
        /// </summary>
        public static string DeliveryState(decimal ordered, decimal done, decimal ready, decimal? now, UnitOfMeasure unit)
        {
            var remaining = done >= ordered ? 0m : ordered - done;
            var parts = new List<string>
            {
                (remaining == 0m ? TradeState.Delivered : done > 0m ? TradeState.InPart : TradeState.Ordered).Text
            };
            if (remaining > 0m && ready < remaining)
                parts.Add(TradeState.Short(remaining - Math.Max(ready, 0m), unit).Text);
            if (Over(ordered, done, now) is decimal over)
                parts.Add($"{ItemLines.Text(over, unit)} more than ordered");
            return string.Join(" · ", parts);
        }

        /// <summary>Whether a delivery line needs a look on the page (amber): the shelf cannot cover what remains, or what leaves now goes past the order.</summary>
        public static bool NeedsALook(decimal ordered, decimal done, decimal ready, decimal? now)
        {
            var remaining = done >= ordered ? 0m : ordered - done;
            return (remaining > 0m && ready < remaining) || Over(ordered, done, now) is not null;
        }

        /// <summary>How much what leaves now takes a line past its order; null when it does not.</summary>
        public static decimal? Over(decimal ordered, decimal done, decimal? now) =>
            now is decimal leaving && leaving > 0m && done + leaving > ordered ? done + leaving - ordered : null;

        /// <summary>The serial numbers typed in a cell: separated by spaces, commas, semicolons or new lines (as a scanner types them).</summary>
        public static List<string> Serials(string? text) =>
            (text ?? "").Split(SerialSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        private static readonly char[] SerialSeparators = [' ', ',', ';', '\t', '\r', '\n'];

        // ---- Inside ---------------------------------------------------------------------------------

        // An order line's numbers on its delivery row, each in the item's unit.
        private static void Numbers(SaleFormData.DeliveredRow row, Item item, UnitOfMeasure unit, LineProgress line, decimal ready)
        {
            row.ItemName = item.Name;
            row.Unit = unit.Code;
            row.Ordered = ItemLines.InUnit(line.Ordered, unit);
            row.DeliveredBefore = ItemLines.InUnit(line.Done, unit);
            row.Remaining = ItemLines.InUnit(line.Remaining, unit);
            row.Ready = ItemLines.InUnit(ready, unit);
            row.State = DeliveryState(line.Ordered, line.Done, ready, row.Quantity, unit);
        }

        // The serial numbers chosen for a delivery row, each a lot of one of this item with nothing of it left yet - not
        // delivered, not sent to a production (ItemLot: what is left of a lot is its quantity less those).
        private static List<ItemLot> SerialsOf(IProcessData data, Item item, decimal quantity, List<string> serials, string where)
        {
            if (serials.Count == 0)
                return [];
            if (item.Tracking != ItemTracking.Serial)
                throw new StockException($"{where}: {item.Code} has no serial number per piece; leave Serial numbers empty.");
            if (serials.Count > quantity)
                throw new StockException($"{where}: {ItemLines.Number(quantity)} leave now and {serials.Count} serial numbers are given; give one serial number per piece.");
            if (serials.GroupBy(s => s, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
                throw new StockException($"{where}: {twice.Key} is given twice.");
            var found = data.Query<ItemLot>().Where(l => serials.Contains(l.Number)).ToList();
            var lots = new List<ItemLot>();
            foreach (var serial in serials)
            {
                var lot = found.FirstOrDefault(l => string.Equals(l.Number, serial, StringComparison.OrdinalIgnoreCase));
                if (lot is null || lot.ItemId != item.Id)
                    throw new StockException($"{where}: {serial} is not a serial number of {item.Code}.");
                lots.Add(lot);
            }
            var ids = lots.Select(l => l.Id).ToList();
            var maybe = lots.Select(l => (Guid?)l.Id).ToList();
            var delivered = data.Query<ItemLotDelivery>().Where(d => ids.Contains(d.ItemLotId))
                .Select(d => new { d.ItemLotId, d.Quantity }).ToList()
                .GroupBy(d => d.ItemLotId).ToDictionary(g => g.Key, g => g.Sum(d => d.Quantity));
            var used = data.Query<ProductionItemPart>().Where(p => maybe.Contains(p.ItemLotId))
                .Select(p => new { p.ItemLotId, p.Quantity }).ToList()
                .GroupBy(p => p.ItemLotId!.Value).ToDictionary(g => g.Key, g => g.Sum(p => p.Quantity));
            foreach (var lot in lots)
                if (lot.Quantity - delivered.GetValueOrDefault(lot.Id) - used.GetValueOrDefault(lot.Id) <= 0m)
                    throw new StockException($"{where}: {lot.Number} has already left.");
            return lots;
        }

        // The order's lines by item, and their items by code (removed ones too: OrderProgress.ItemsOf).
        private static (Dictionary<Guid, LineProgress> Lines, Dictionary<string, Item> Items) OrderItems(IProcessData data, Guid saleId)
        {
            var progress = OrderProgress.OfSale(data, saleId).ToDictionary(p => p.ItemId);
            return (progress, OrderProgress.ItemsOf(data, progress.Values));
        }

        /// <summary>What is Ready of these items in the default warehouse (where a sale is delivered from), item -> how many.</summary>
        public static Dictionary<Guid, decimal> ReadyNow(IProcessData data, IReadOnlyCollection<Guid> itemIds)
        {
            var ids = itemIds.Distinct().ToList();
            if (ids.Count == 0 || WarehouseStock.DefaultId(data) is not Guid warehouse)
                return new Dictionary<Guid, decimal>();
            return data.Query<Stock>().Where(s => s.WarehouseId == warehouse && ids.Contains(s.ItemId)).ToList()
                .ToDictionary(s => s.ItemId, s => s.Ready);
        }

        // A percentage a line keeps (DECIMAL(5,2), 0-100); empty is none given.
        private static bool IsPercent(decimal? percent) =>
            percent is not decimal value || (value >= 0m && value <= 100m && decimal.Round(value, 2) == value);
    }
}
