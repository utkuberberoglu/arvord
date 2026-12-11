using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The price lists in use and what using one stops, in one place (beside <see cref="RemoveFromUse"/>): the Price lists page
    /// (its columns and its dialog's refusals), the Company page and the Item card read them here. Reads only.
    /// - In use: a list not removed from use (<see cref="InUse"/>, <see cref="IsInUse"/>) - what a company and an item's sale
    ///   price can be given; a removed list's prices are kept (their history) and shown nowhere.
    /// - In use by a company: a company in use whose PriceListId is the list. The Company page refuses a list not in use, so a
    ///   list is not removed while a company in use has it (<see cref="RemovalProblem"/>).
    /// - Priced items: the items in use with a price in the list (ItemPrice). The prices are in the list's currency, so the
    ///   currency of a list that has prices does not change: they would all read as another currency's (<see cref="CurrencyChangeProblem"/>).
    /// </summary>
    public static class PriceListUse
    {
        /// <summary>A price list's name's column length.</summary>
        public const int NameLength = 100;

        // How many companies a refusal names before "and N more".
        private const int NamedAtMost = 3;

        /// <summary>The price lists in use, by name.</summary>
        public static List<PriceList> InUse(IProcessData data) =>
            data.Query<PriceList>().Where(p => !p.IsDeleted).OrderBy(p => p.Name).ToList();

        /// <summary>Whether a price list is there and in use: what a company and an item's sale price can be given.</summary>
        public static bool IsInUse(IProcessData data, Guid listId) =>
            data.Query<PriceList>().Any(p => p.Id == listId && !p.IsDeleted);

        /// <summary>How many items in use have a price in each of these lists (list -> count; a list without any is not in it).</summary>
        public static Dictionary<Guid, int> ItemsPriced(IProcessData data, List<Guid> listIds) =>
            (from p in data.Query<ItemPrice>()
             where listIds.Contains(p.PriceListId)
             join i in data.Query<Item>() on p.ItemId equals i.Id
             where !i.IsDeleted
             select p.PriceListId)
            .ToList()
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        /// <summary>How many companies in use get each list (list -> count; a list nobody gets is not in it).</summary>
        public static Dictionary<Guid, int> CompaniesUsing(IProcessData data) =>
            data.Query<Company>()
                .Where(c => !c.IsDeleted && c.PriceListId != null)
                .Select(c => c.PriceListId)
                .ToList()
                .OfType<Guid>()
                .GroupBy(id => id)
                .ToDictionary(g => g.Key, g => g.Count());

        /// <summary>
        /// Why the list cannot be removed from use: companies in use still get it (named, a few at most). Null: it may go.
        /// </summary>
        public static string? RemovalProblem(IProcessData data, PriceList list)
        {
            var listId = list.Id;
            var names = data.Query<Company>()
                .Where(c => !c.IsDeleted && c.PriceListId == listId)
                .OrderBy(c => c.Name)
                .Select(c => c.Name)
                .ToList();
            if (names.Count == 0)
                return null;
            if (names.Count == 1)
                return $"{list.Name} is still {names[0]}'s price list: choose another one, or none, on its Company page first.";
            var named = names.Count <= NamedAtMost
                ? string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]
                : string.Join(", ", names.Take(NamedAtMost)) + $" and {names.Count - NamedAtMost} more";
            return $"{list.Name} is still the price list of {named}: choose another one, or none, on their Company pages first.";
        }

        /// <summary>
        /// Why the list's currency cannot change to this one: it has prices, which are in its currency. Null: it may change (or
        /// does not change).
        /// </summary>
        public static string? CurrencyChangeProblem(IProcessData data, PriceList list, Currency wanted)
        {
            if (list.CurrencyId == wanted.Id)
                return null;
            var listId = list.Id;
            if (!data.Query<ItemPrice>().Any(p => p.PriceListId == listId))
                return null;
            var currencyId = list.CurrencyId;
            var now = data.Query<Currency>().Where(c => c.Id == currencyId).Select(c => c.Code).FirstOrDefault();
            return $"{list.Name}'s prices are in {now}: they would all read as {wanted.Code} prices. Make a new price list in {wanted.Code} instead.";
        }
    }
}
