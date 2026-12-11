using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.PriceLists
{
    public sealed partial class PriceListsProcess
    {
        /// <summary>
        /// "pricelist" on the page (read only): what the dialog opens with. Args: id - the list to edit (none: a new one, with the
        /// default currency filled). Its name and currency's code; Problem: why it cannot be removed from use
        /// (PriceListUse.RemovalProblem - the line says why and there is no box) or, when it can go, the confirmation's sentence
        /// (Confirm); a new list has nothing to remove.
        /// </summary>
        [Command("pricelist", ReadOnly = true)]
        public object OpenPriceList(CommandRequest<PriceListsFormData> request)
        {
            var data = request.Context.Data;
            if (request.Arg<Guid?>("id") is not Guid chosen || data.Query<PriceList>().FirstOrDefault(p => p.Id == chosen && !p.IsDeleted) is not { } list)
                return new { Found = false, Currency = Currencies.ByCode(data, null)?.Code };
            return new
            {
                Found = true,
                list.Id,
                list.Name,
                Currency = data.Query<Currency>().Where(c => c.Id == list.CurrencyId).Select(c => c.Code).FirstOrDefault(),
                Problem = PriceListUse.RemovalProblem(data, list),
                Confirm = $"Remove {list.Name} from use? Removed, it can't be chosen for a company or for an item's sale prices any more; sales already made keep the prices they were agreed at."
            };
        }

        /// <summary>
        /// "save" on the page: the dialog's price list. Args: id (none: a new one), remove (true only after the page's
        /// confirmation). Name given, at most its column's length and unique among the lists in use; a currency in use (an empty
        /// box: the default currency, as every form that takes one - Currencies.ByCode); the currency of a list that has prices
        /// does not change (PriceListUse.CurrencyChangeProblem). Remove from use only when PriceListUse.RemovalProblem lets it.
        /// Answers the sentence the page shows.
        /// </summary>
        [Command("save")]
        public CommandResult Save(CommandRequest<PriceListsFormData> request)
        {
            var form = request.Form;
            var data = request.Context.Data;
            var set = data.Set<PriceList>();
            var id = request.Arg<Guid?>("id");
            var list = id is Guid chosen ? data.Query<PriceList>().FirstOrDefault(p => p.Id == chosen && !p.IsDeleted) : null;
            if (id is not null && list is null)
                return CommandResult.Fail("This price list is no longer in use; close the dialog and look at the list again.");

            if (request.Arg<bool>("remove"))
            {
                if (list is null)
                    return CommandResult.Fail("A new price list has nothing to remove.");
                if (PriceListUse.RemovalProblem(data, list) is string problem)
                    return CommandResult.Fail(problem);
                list.IsDeleted = true;
                set.Update(list);
                return CommandResult.Ok($"{list.Name} is removed from use.");
            }

            var name = form.ListName?.Trim() ?? "";
            if (name.Length == 0)
                return CommandResult.Fail("Give the price list a name.");
            if (name.Length > PriceListUse.NameLength)
                return CommandResult.Fail($"A price list's name is at most {PriceListUse.NameLength} characters.");
            var self = list?.Id ?? Guid.Empty;
            if (data.Query<PriceList>().Any(p => !p.IsDeleted && p.Name == name && p.Id != self))
                return CommandResult.Fail($"Another price list is called {name}; give this one another name.");
            var currency = Currencies.ByCode(data, form.Currency);
            if (currency is null)
                return CommandResult.Fail($"There is no currency \"{form.Currency?.Trim()}\" in use; choose one of {Currencies.Codes(data)}.");
            if (list is not null && PriceListUse.CurrencyChangeProblem(data, list, currency) is string changing)
                return CommandResult.Fail(changing);

            var added = list is null;
            list ??= new PriceList();
            list.Name = name;
            list.CurrencyId = currency.Id;
            if (added)
                set.Add(list);
            else
                set.Update(list);
            return CommandResult.Ok(added ? $"{name} is added." : $"{name} is saved.");
        }
    }
}
