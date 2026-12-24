using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Purchase
{
    /// <summary>A Buy line as checked: its item and unit, how many, at what price, its discount % and its tax (empty: none), its row (from 1).</summary>
    public sealed record OrderLine(Item Item, UnitOfMeasure Unit, decimal Quantity, decimal UnitPrice, decimal? DiscountPercent,
        TaxRate? Tax, int Row)
    {
        /// <summary>The line as money reads it (<see cref="Money"/>).</summary>
        public DocumentLine Document => new(Quantity, UnitPrice, DiscountPercent, Tax);
    }

    /// <summary>What one receiving row brings now: the order line it is for, how many came, the supplier's lot and expiry given, its row.</summary>
    public sealed record ReceiptLine(Item Item, UnitOfMeasure Unit, LineProgress Line, decimal Quantity, string? SupplierLot,
        DateTime? ExpiresOn, int Row);

    /// <summary>
    /// Buy's two tables read the one way every rule of the process needs them: the order's lines (Lines) - the worked-out
    /// cells filled as the person types (<see cref="Work"/>: name, unit, a unit price from the supplier's best price for the
    /// quantity while it is empty, the amount; a line's tax is chosen, by its Id - <see cref="LineTaxes"/>) and the lines
    /// checked (<see cref="Read"/>) - and the receiving rows (Received): the order's lines with what came of each so far and
    /// what remains, Received now filled with it (<see cref="RowsFor"/>, <see cref="WorkReceived"/>), and what comes now,
    /// checked (<see cref="ReadReceipts"/>). The checks throw a <see cref="StockException"/> whose message is for the person.
    /// </summary>
    public static class PurchaseLines
    {
        /// <summary>The longest supplier's lot number a lot keeps (ItemLot.SupplierNumber).</summary>
        public const int SupplierLotLength = 100;

        // ---- The order's lines ------------------------------------------------------------------------

        /// <summary>
        /// The worked-out cells of every line, as typed so far (never refuses: a row it cannot read is left without them):
        /// the item's name and unit; the supplier's best valid price for the quantity
        /// (<see cref="SupplierPrices.Best(IFlowContext, Guid, Guid, Guid, decimal, DateTime)"/>, on the company's today) while
        /// the unit price is empty; the amount before tax in the currency's decimals (<see cref="Money.Line(DocumentLine, Currency)"/>).
        /// The tax is never filled here - choosing the item fills its default once (<see cref="ItemChoices"/>), so a Tax emptied
        /// afterwards stays empty and means no tax -; only its hidden Id follows what Tax shows (<see cref="LineTaxes.IdFor"/>).
        /// </summary>
        public static void Work(IFlowContext context, PurchaseFormData form)
        {
            var rows = form.Lines;
            if (rows is null || rows.Count == 0)
                return;
            var data = context.Data;
            var items = ItemLines.ByCode(data, rows.Select(r => r.ItemCode));
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var taxes = Inventory.Taxes.ForPurchase(context, rows.Select(r => r.TaxId));
            var currency = Currencies.ByCode(data, form.Currency);
            var supplier = form.Supplier?.Id;
            DateTime? today = null; // the company's, read once and only when a price is looked up
            foreach (var row in rows)
            {
                row.TaxId = taxes.IdFor(row.Tax, row.TaxId);
                if (row.ItemCode?.Trim() is not { Length: > 0 } code || !items.TryGetValue(code, out var item))
                {
                    row.ItemName = null;
                    row.Unit = null;
                    row.Amount = null;
                    continue;
                }
                row.ItemName = item.Name;
                row.Unit = units.GetValueOrDefault(item.UnitOfMeasureId)?.Code;
                if (row.UnitPrice is null && row.Quantity is decimal wanted && wanted > 0 && supplier is Guid company && currency is not null)
                    row.UnitPrice = SupplierPrices.Best(context, company, item.Id, currency.Id, wanted, today ??= CompanyClock.TodayOf(context))?.UnitPrice;
                row.Amount = row.Quantity is decimal quantity && row.UnitPrice is decimal price && currency is not null
                    ? Money.Line(new DocumentLine(quantity, price, row.DiscountPercent), currency).Net
                    : null;
            }
        }

        /// <summary>
        /// The lines checked, with the order's currency: at least one among the rows given (an empty table is refused by the
        /// steps, where Lines is required); each an item in use, once, with a quantity its unit
        /// takes (<see cref="ItemLines.Read{TRow}"/>), a unit price (0 or more), a discount between 0 and 100 and a tax chosen
        /// from the list or none (<see cref="LineTaxes.Read"/>). Empty rows are left out.
        /// </summary>
        public static (List<OrderLine> Lines, Currency Currency) Read(IFlowContext context, PurchaseFormData form)
        {
            var data = context.Data;
            var currency = Currencies.ByCode(data, form.Currency)
                ?? throw new StockException($"Currency: choose one of {Currencies.Codes(data)}.");
            var stock = new StockBook(context);
            var taxes = Inventory.Taxes.ForPurchase(context, (form.Lines ?? []).Select(r => r.TaxId));
            var lines = new List<OrderLine>();
            foreach (var (item, quantity, number) in ItemLines.Read(stock, form.Lines, r => r.ItemCode, r => r.Quantity, "Lines"))
            {
                var row = form.Lines![number - 1];
                if (row.UnitPrice is not decimal price)
                    throw new StockException($"Lines, row {number}: give the unit price ({item.Code} has no valid price from this supplier for {ItemLines.Number(quantity)}).");
                if (price < 0)
                    throw new StockException($"Lines, row {number}: the unit price cannot be below zero.");
                if (row.DiscountPercent is < 0 or > 100)
                    throw new StockException($"Lines, row {number}: give a discount from 0 to 100%.");
                var tax = taxes.Read(row.Tax, row.TaxId, $"Lines, row {number}");
                lines.Add(new OrderLine(item, stock.UnitOf(item), quantity, price, row.DiscountPercent, tax, number));
            }
            // An empty table is the design's to refuse (Lines is required on the Quote and Order steps: one message, the
            // product's); rows with neither an item nor a quantity in them are no line either, and only this can say so.
            if (lines.Count == 0 && form.Lines is { Count: > 0 })
                throw new StockException("Lines: give at least one line with an item and a quantity.");
            return (lines, currency);
        }

        // ---- The receiving rows -----------------------------------------------------------------------

        /// <summary>
        /// The receiving table as the step opens (each time: a Receive part's return reads what remains then): one row per line
        /// of the order, by code, with its name, unit, ordered, received so far and remaining (<see cref="OrderProgress.OfPurchase"/>),
        /// and Received now filled with what remains (<see cref="ComingNow"/>) - a whole delivery is one press, a short one a
        /// change of the rows that differ; a row emptied is nothing come for that line (<see cref="ReadReceipts"/>).
        /// </summary>
        public static List<PurchaseFormData.ReceivedRow> RowsFor(IFlowContext context)
        {
            var data = context.Data;
            var progress = OrderProgress.OfPurchase(data, context.InstanceId);
            var ids = progress.Select(p => p.ItemId).ToList();
            var items = data.Query<Item>().Where(i => ids.Contains(i.Id)).ToList().ToDictionary(i => i.Id);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            return progress
                .Where(p => items.ContainsKey(p.ItemId))
                .OrderBy(p => items[p.ItemId].Code, StringComparer.OrdinalIgnoreCase)
                .Select(p =>
                {
                    var item = items[p.ItemId];
                    var unit = units[item.UnitOfMeasureId];
                    var row = new PurchaseFormData.ReceivedRow { ItemCode = item.Code, Quantity = ComingNow(p.Remaining, unit) };
                    Numbers(row, item, unit, p);
                    return row;
                })
                .ToList();
        }

        /// <summary>
        /// The worked-out cells of the receiving rows (name, unit, ordered, received so far, remaining), from the order's lines
        /// and their own items (an item removed from use after it was ordered still comes - OrderProgress.ItemsOf).
        /// </summary>
        public static void WorkReceived(IFlowContext context, PurchaseFormData form)
        {
            var rows = form.Received;
            if (rows is null || rows.Count == 0)
                return;
            var data = context.Data;
            var (progress, items) = OrderItems(data, context.InstanceId);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            foreach (var row in rows)
            {
                if (row.ItemCode?.Trim() is { Length: > 0 } code && items.TryGetValue(code, out var item) && progress.TryGetValue(item.Id, out var line))
                    Numbers(row, item, units[item.UnitOfMeasureId], line);
                else
                {
                    row.ItemName = null;
                    row.Unit = null;
                    row.Ordered = null;
                    row.ReceivedBefore = null;
                    row.Remaining = null;
                }
            }
        }

        /// <summary>
        /// What comes now, checked: rows with nothing typed in them are left out; each one with a quantity is a line of this
        /// order (its own item, removed from use since or not), once, in a quantity its unit takes; a supplier's lot only for an
        /// item followed by lot or serial, an expiry only for one with a shelf life. More than remains is taken (the page warns,
        /// nothing refuses it).
        /// </summary>
        public static List<ReceiptLine> ReadReceipts(IFlowContext context, PurchaseFormData form)
        {
            var data = context.Data;
            var (progress, items) = OrderItems(data, context.InstanceId);
            var stock = new StockBook(context);
            var receipts = new List<ReceiptLine>();
            var number = 0;
            foreach (var row in form.Received ?? [])
            {
                number++;
                var lot = row.SupplierLot?.Trim();
                var code = row.ItemCode?.Trim() ?? "";
                if (row.Quantity is null or 0 && string.IsNullOrEmpty(lot) && row.ExpiresOn is null)
                    continue; // nothing of it came now
                var where = $"Receiving, row {number}";
                if (!items.TryGetValue(code, out var item) || !progress.TryGetValue(item.Id, out var line))
                    throw new StockException($"{where}: {(code.Length == 0 ? "choose the item" : code + " is not on this order")}.");
                if (row.Quantity is null or 0)
                    throw new StockException($"{where}: give how many of {item.Code} came (Received now).");
                var quantity = ItemLines.Quantity(stock, item, row.Quantity, where);
                if (receipts.FirstOrDefault(r => r.Item.Id == item.Id) is { } same)
                    throw new StockException($"{where}: {item.Code} is already on row {same.Row}; put it on one row.");
                if (!string.IsNullOrEmpty(lot) && item.Tracking == ItemTracking.None)
                    throw new StockException($"{where}: {item.Code} is not followed by lot or serial; leave Supplier lot empty.");
                if (lot is { Length: > SupplierLotLength })
                    throw new StockException($"{where}: the supplier's lot is at most {SupplierLotLength} characters.");
                if (row.ExpiresOn is not null && item.ShelfLifeDays is null)
                    throw new StockException($"{where}: {item.Code} does not expire; leave Expiry empty.");
                receipts.Add(new ReceiptLine(item, stock.UnitOf(item), line, quantity, string.IsNullOrEmpty(lot) ? null : lot, row.ExpiresOn?.Date, number));
            }
            return receipts;
        }

        /// <summary>What a receiving row's Received now starts with: what remains of its line, in the unit's decimals; empty when nothing remains.</summary>
        public static decimal? ComingNow(decimal remaining, UnitOfMeasure unit) =>
            remaining > 0m ? ItemLines.InUnit(remaining, unit) : null;

        /// <summary>
        /// The lots or serial numbers one step gave an item, as a cell reads them: one or two by number, more as the first
        /// and the last with how many ("TP-0000001 – TP-0000024 (24)"); null when none.
        /// </summary>
        public static string? LotText(IReadOnlyList<string> numbers) => numbers.Count switch
        {
            0 => null,
            1 or 2 => string.Join(", ", numbers),
            _ => $"{numbers[0]} – {numbers[^1]} ({numbers.Count})"
        };

        // The order's lines by item, and their items by code (removed ones too: OrderProgress.ItemsOf), as Sale's delivering reads them.
        private static (Dictionary<Guid, LineProgress> Lines, Dictionary<string, Item> Items) OrderItems(IProcessData data, Guid purchaseId)
        {
            var progress = OrderProgress.OfPurchase(data, purchaseId).ToDictionary(p => p.ItemId);
            return (progress, OrderProgress.ItemsOf(data, progress.Values));
        }

        // A receiving row's worked-out numbers from its order line, in the unit's decimals.
        private static void Numbers(PurchaseFormData.ReceivedRow row, Item item, UnitOfMeasure unit, LineProgress line)
        {
            row.ItemName = item.Name;
            row.Unit = unit.Code;
            row.Ordered = ItemLines.InUnit(line.Ordered, unit);
            row.ReceivedBefore = ItemLines.InUnit(line.Done, unit);
            row.Remaining = ItemLines.InUnit(line.Remaining, unit);
        }
    }
}
