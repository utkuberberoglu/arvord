using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.PriceLists
{
    public sealed partial class PriceListsProcess
    {
        /// <summary>
        /// The price lists in use (by name) whose name or currency code holds the search: name, currency, how many items in use
        /// have a price in it and how many companies in use get it (<see cref="PriceListUse"/>). Edit opens the dialog on this page.
        /// A row (parent) opens onto that list's item prices in a table of their own, read only: Code, Name, Price (in the list's
        /// currency, a price's decimals as Money.PriceText gives them), by code. Prices are entered on the Item card.
        /// </summary>
        [RowAction(typeof(PriceListsProcess), "Edit", Fill = "PriceList=Id")]
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<PriceListsFormData> request)
        {
            var data = request.Context.Data;
            var currencies = Currencies.All(data);
            if (request.Arg<Guid?>("parent") is Guid parent)
                return PricesIn(data, parent, currencies);

            var search = request.Form.Search?.Trim() ?? "";
            var lists = PriceListUse.InUse(data)
                .Where(p => search == "" || p.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(currencies.GetValueOrDefault(p.CurrencyId)?.Code, search, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var priced = PriceListUse.ItemsPriced(data, lists.Select(p => p.Id).ToList());
            var companies = PriceListUse.CompaniesUsing(data);
            return lists.Select(p => new
            {
                p.Id,
                p.Name,
                Currency = currencies.GetValueOrDefault(p.CurrencyId)?.Code ?? "",
                Items = priced.GetValueOrDefault(p.Id),
                Customers = companies.GetValueOrDefault(p.Id),
                HasChildren = true
            }).ToList();
        }

        // A list's item prices (the items in use), by code, as a table of their own under its row.
        private static object PricesIn(IProcessData data, Guid listId, Dictionary<Guid, Currency> currencies)
        {
            var currencyId = data.Query<PriceList>().Where(p => p.Id == listId).Select(p => (Guid?)p.CurrencyId).FirstOrDefault();
            var currency = currencyId is Guid id ? currencies.GetValueOrDefault(id) : null;
            var rows = (from p in data.Query<ItemPrice>()
                        where p.PriceListId == listId
                        join i in data.Query<Item>() on p.ItemId equals i.Id
                        where !i.IsDeleted
                        select new { i.Id, i.Code, i.Name, p.UnitPrice })
                .ToList()
                .OrderBy(r => r.Code, StringComparer.OrdinalIgnoreCase)
                .Select(r => new
                {
                    r.Id,
                    r.Code,
                    r.Name,
                    Price = currency is null ? ItemLines.Number(r.UnitPrice) : $"{currency.Code} {Money.PriceText(r.UnitPrice, currency)}"
                })
                .ToList();
            return new
            {
                Columns = new[] { "Code", "Name", "Price" },
                Labels = new[] { "Code", "Name", "Price" },
                Rows = rows,
                Empty = "No item has a price in this list yet. An item's sale prices are given on its Item card."
            };
        }
    }
}
