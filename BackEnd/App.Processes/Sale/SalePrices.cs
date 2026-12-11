using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    /// <summary>
    /// A sale's prices from the customer's price list (EXPERIENCE.md "Sale": the unit price from the customer's price list,
    /// changeable): the list the company gets (Company.PriceListId), in use, when it is in the sale's currency - no exchange
    /// rates, so a list in another currency gives no price. A customer without a list gets none: the package has no default
    /// list (PriceList has no default mark). Reads only.
    /// </summary>
    public static class SalePrices
    {
        /// <summary>The customer's list prices of these items in this currency (item -> unit price); empty when there are none.</summary>
        public static Dictionary<Guid, decimal> For(IProcessData data, Guid? customerId, string? currencyCode, IReadOnlyCollection<Guid> itemIds)
        {
            var none = new Dictionary<Guid, decimal>();
            var ids = itemIds.Distinct().ToList();
            if (customerId is not Guid customer || ids.Count == 0)
                return none;
            var listId = data.Query<Company>().Where(c => c.Id == customer).Select(c => c.PriceListId).FirstOrDefault();
            if (listId is not Guid list)
                return none;
            var currency = Currencies.ByCode(data, currencyCode);
            if (currency is null || !data.Query<PriceList>().Any(p => p.Id == list && !p.IsDeleted && p.CurrencyId == currency.Id))
                return none;
            return data.Query<ItemPrice>().Where(p => p.PriceListId == list && ids.Contains(p.ItemId)).ToList()
                .ToDictionary(p => p.ItemId, p => p.UnitPrice);
        }

        /// <summary>The currency of the customer's price list in use (its code); null when the customer has none.</summary>
        public static string? ListCurrency(IProcessData data, Guid customerId)
        {
            var listId = data.Query<Company>().Where(c => c.Id == customerId).Select(c => c.PriceListId).FirstOrDefault();
            if (listId is not Guid list)
                return null;
            return (from p in data.Query<PriceList>()
                    where p.Id == list && !p.IsDeleted
                    join c in data.Query<Currency>() on p.CurrencyId equals c.Id
                    select c.Code).FirstOrDefault();
        }
    }
}
