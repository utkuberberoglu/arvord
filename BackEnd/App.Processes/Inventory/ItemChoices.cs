using System.Linq.Expressions;
using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The columns of a lines table's row an item choice fills (SDK 1.17, LookupItem.FillColumn), named on the row class; a
    /// column left null is not filled. Tax and TaxId go together: the item's default tax - its name shown in Tax, its Id in
    /// TaxId, the one the line is written from (<see cref="LineTaxes"/>) - when it has one in use, else both emptied. UnitPrice
    /// is filled only with Prices: the caller's prices for the items listed (item -> unit price; an item without one leaves
    /// the cell empty) - the supplier's or the customer's, the caller knows which. OnlyForSale lists only items that can be sold.
    /// </summary>
    public sealed class ItemColumns<TRow> where TRow : class
    {
        public Expression<Func<TRow, object?>>? Name { get; init; }
        public Expression<Func<TRow, object?>>? Unit { get; init; }
        public Expression<Func<TRow, object?>>? Tax { get; init; }
        public Expression<Func<TRow, object?>>? TaxId { get; init; }
        public Expression<Func<TRow, object?>>? UnitPrice { get; init; }
        public Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, decimal>>? Prices { get; init; }
        public bool OnlyForSale { get; init; }
    }

    /// <summary>
    /// Choosing an item on a row of a lines table (an order, a receipt, a delivery, a count, a recipe's parts), the same way
    /// everywhere: the items in use whose code or name holds what is typed, by code (the first 20); the value put in the
    /// cell is the item's code (what <see cref="ItemLines.Read{TRow}"/> reads), shown with its name; choosing one fills the
    /// row's columns the caller names - its name, its unit's code, its default tax (in use), a unit price.
    ///
    ///   [Lookup("&lt;item-code-column-guid&gt;")]
    ///   public IEnumerable&lt;LookupItem&lt;PurchaseFormData&gt;&gt; LineItems(LookupRequest&lt;PurchaseFormData&gt; request) =>
    ///       ItemChoices.For(request, new ItemColumns&lt;PurchaseFormData.LinesRow&gt; { Name = r => r.ItemName, Unit = r => r.Unit });
    /// </summary>
    public static class ItemChoices
    {
        /// <summary>How many items one choice list holds (as the Item card's code list).</summary>
        public const int Listed = 20;

        public static IEnumerable<LookupItem<TForm>> For<TForm, TRow>(LookupRequest<TForm> request, ItemColumns<TRow> columns)
            where TForm : class where TRow : class
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var query = data.Query<Item>().Where(i => !i.IsDeleted && (q == "" || i.Code.Contains(q) || i.Name.Contains(q)));
            if (columns.OnlyForSale)
                query = query.Where(i => i.IsForSale);
            var items = query.OrderBy(i => i.Code).Take(Listed).ToList();
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id, u => u.Code);
            var taxes = (columns.Tax is not null || columns.TaxId is not null) && items.Any(i => i.TaxRateId != null)
                ? Taxes.InUseById(request.Context)
                : new Dictionary<Guid, TaxRate>();
            var prices = columns.UnitPrice is not null && columns.Prices is not null && items.Count > 0
                ? columns.Prices(items.Select(i => i.Id).ToList())
                : null;
            var choices = new List<LookupItem<TForm>>();
            foreach (var item in items)
            {
                var choice = new LookupItem<TForm>(item.Code, item.Code, item.Name);
                if (columns.Name is not null)
                    choice.FillColumn(columns.Name, item.Name);
                if (columns.Unit is not null)
                    choice.FillColumn(columns.Unit, units.GetValueOrDefault(item.UnitOfMeasureId));
                var tax = Taxes.Default(taxes, item.TaxRateId);
                if (columns.Tax is not null)
                    choice.FillColumn(columns.Tax, tax?.Name);
                if (columns.TaxId is not null)
                    choice.FillColumn(columns.TaxId, tax?.Id.ToString());
                if (columns.UnitPrice is not null && prices is not null)
                    choice.FillColumn(columns.UnitPrice, prices.TryGetValue(item.Id, out var price) ? price : null);
                choices.Add(choice);
            }
            return choices;
        }
    }
}
