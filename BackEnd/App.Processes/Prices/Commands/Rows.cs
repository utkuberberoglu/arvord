using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Prices
{
    public sealed partial class PricesProcess
    {
        /// <summary>A price ending within this many days says so (DESIGN.md "Prices": "Ends in N days" within 7 days).</summary>
        public const int EndingSoonDays = 7;

        /// <summary>
        /// The suppliers' prices in use as the find row asks (item code or name, or supplier, holds the search; one currency or
        /// all; only the valid ones - on the company's today, as Buy takes a price), by currency, item and the lowest price
        /// first, each unit price in its currency's decimals. Valid until is quiet while far off, says "Ends in N days" within
        /// <see cref="EndingSoonDays"/> days and
        /// "Expired" once past (only seen with Only valid off). Opening a price shows its notes, newest first, in a table of
        /// their own (when, who wrote it - the step that wrote it -, the note). Add note opens the note form on the price;
        /// Order opens Buy with the supplier, currency, item, quantity and price filled, and the item's default tax (in use: its
        /// name and Id, as choosing the item fills them).
        /// </summary>
        [RowAction(typeof(QuoteNote.QuoteNoteProcess), "Add note", Fill = "Quote=QuoteRef")]
        [RowAction(typeof(Purchase.PurchaseProcess), "Order", Fill = "Supplier=SupplierRef;Currency=Currency;Lines.ItemCode=ItemCode;Lines.Quantity=ForQuantity;Lines.UnitPrice=UnitPrice;Lines.Tax=Tax;Lines.TaxId=TaxId")]
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<PricesFormData> request)
        {
            var data = request.Context.Data;
            if (request.Arg<Guid?>("parent") is Guid parent)
                return new
                {
                    Columns = new[] { "When", "By", "Note" },
                    Labels = new[] { "When", "By", "Note" },
                    Rows = NotesOf(request.Context, parent),
                    Empty = "No notes yet."
                };

            var form = request.Form;
            var today = CompanyClock.TodayOf(request.Context);
            var search = form.Search?.Trim() ?? "";
            var currencies = Currencies.All(data);
            var only = Shown(data, form.Currency);
            var rows = from p in data.Query<SupplierPrice>().Where(q => !q.IsDeleted) // a price taken out of use is in no list
                       join i in data.Query<Item>() on p.ItemId equals i.Id
                       join c in data.Query<Company>() on p.CompanyId equals c.Id
                       select new { p, i, c };
            if (form.OnlyValid == true)
                rows = rows.Where(r => r.p.ValidUntil == null || r.p.ValidUntil >= today);
            if (search != "")
                rows = rows.Where(r => r.i.Code.Contains(search) || r.i.Name.Contains(search) || r.c.Name.Contains(search));
            if (only is Guid currencyId)
                rows = rows.Where(r => r.p.CurrencyId == currencyId);
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var prices = rows
                .Select(r => new
                {
                    r.p.Id, r.p.CurrencyId, r.p.UnitPrice, r.p.Quantity, r.p.ValidUntil, ItemCode = r.i.Code, ItemName = r.i.Name, r.i.UnitOfMeasureId,
                    r.i.TaxRateId, SupplierId = r.c.Id, Supplier = r.c.Name
                })
                .ToList();
            var taxes = Inventory.Taxes.InUseById(request.Context);
            // How many notes each price has, in one read of their own (no count subquery per row).
            var ids = prices.Select(p => p.Id).ToList();
            var notes = ids.Count == 0
                ? new Dictionary<Guid, int>()
                : data.Query<SupplierPriceNote>().Where(n => ids.Contains(n.SupplierPriceId)).Select(n => n.SupplierPriceId).ToList()
                    .GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            return prices
                .Select(r => new { r.Id, r.CurrencyId, r.UnitPrice, r.Quantity, r.ValidUntil, r.ItemCode, r.ItemName, r.UnitOfMeasureId, r.TaxRateId, r.SupplierId, r.Supplier, Notes = notes.GetValueOrDefault(r.Id) })
                .OrderBy(r => currencies[r.CurrencyId].Code, StringComparer.Ordinal)
                .ThenBy(r => r.ItemCode, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.UnitPrice)
                .Select(r =>
                {
                    var currency = currencies[r.CurrencyId];
                    var unit = units[r.UnitOfMeasureId];
                    return new
                    {
                        r.Id,
                        Item = r.ItemName,
                        r.Supplier,
                        Price = $"{currency.Code} {Money.PriceText(r.UnitPrice, currency)}",
                        For = r.Quantity is decimal quantity ? ItemLines.Text(quantity, unit) : "Any",
                        Unit = unit.Code,
                        ValidUntil = Validity(r.ValidUntil, today),
                        r.Notes,
                        HasChildren = r.Notes > 0,
                        QuoteRef = new Reference(r.Id, QuoteNote.QuoteNoteProcess.QuoteText(r.ItemName, r.Supplier, currency, r.UnitPrice)),
                        SupplierRef = new Reference(r.SupplierId, r.Supplier),
                        Currency = currency.Code,
                        r.ItemCode,
                        ForQuantity = r.Quantity is decimal forQuantity ? ItemLines.Shown(forQuantity) : (decimal?)null,
                        r.UnitPrice,
                        Tax = Inventory.Taxes.Default(taxes, r.TaxRateId)?.Name,
                        TaxId = Inventory.Taxes.Default(taxes, r.TaxRateId)?.Id.ToString()
                    };
                })
                .ToList();
        }

        /// <summary>
        /// A price's last day as the list shows it: the day while it is more than <see cref="EndingSoonDays"/> days off, "Ends in
        /// N days" (amber, the day under it) within them, "Expired" (slate) once past; "No end" without one.
        /// </summary>
        public static object Validity(DateTime? validUntil, DateTime today)
        {
            if (validUntil is not DateTime until)
                return "No end";
            var days = (until.Date - today.Date).Days;
            if (days < 0)
                return TradeState.Expired.Cell(TradeState.Day(until));
            return days <= EndingSoonDays ? TradeState.EndsIn(days).Cell(TradeState.Day(until)) : (object)TradeState.Day(until);
        }

        // The currency the find row asks for (null: all of them - "All", empty or a code not in use).
        private static Guid? Shown(IProcessData data, string? code) =>
            string.IsNullOrWhiteSpace(code) || code.Trim().Equals(AllCurrencies, StringComparison.OrdinalIgnoreCase)
                ? null
                : Currencies.ByCode(data, code)?.Id;

        // A price's notes, newest first: when (the day on the company's clock), who wrote it (the step that wrote it), the note.
        private static List<object> NotesOf(IFlowContext context, Guid price)
        {
            var notes = (from n in context.Data.Query<SupplierPriceNote>()
                         where n.SupplierPriceId == price
                         join s in context.Query<WorkflowStep>() on n.WorkflowStepId equals s.Id
                         join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                         join u in context.Query<User>() on a.UserId equals u.Id
                         orderby a.CreatedAt descending
                         select new { n.Id, a.CreatedAt, u.FirstName, u.LastName, n.Text })
                .ToList();
            if (notes.Count == 0)
                return [];
            var clock = CompanyClock.Of(context);
            return notes.Select(n => (object)new { n.Id, When = clock.Day(n.CreatedAt), By = $"{n.FirstName} {n.LastName}", Note = n.Text }).ToList();
        }
    }
}
