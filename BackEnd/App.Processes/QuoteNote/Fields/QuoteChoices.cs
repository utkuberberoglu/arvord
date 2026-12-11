using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.QuoteNote
{
    public sealed partial class QuoteNoteProcess
    {
        /// <summary>
        /// "Quote": the prices in use whose item (code or name) or supplier holds what is typed, by item code and then the
        /// lowest price first; each reads as Prices writes it (<see cref="QuoteText"/>).
        /// </summary>
        [Lookup("8cb5394b-0cf0-5ea9-a5a7-db041576983c")] // the field's Id (TemplateWorkflowFields.Id): "Quote"
        public IEnumerable<LookupItem<QuoteNoteFormData>> QuoteChoices(LookupRequest<QuoteNoteFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var currencies = Currencies.All(data);
            return (from p in data.Query<SupplierPrice>()
                    join i in data.Query<Item>() on p.ItemId equals i.Id
                    join c in data.Query<Company>() on p.CompanyId equals c.Id
                    where !p.IsDeleted && (q == "" || i.Code.Contains(q) || i.Name.Contains(q) || c.Name.Contains(q))
                    orderby i.Code, p.UnitPrice
                    select new { p.Id, i.Code, i.Name, Supplier = c.Name, p.UnitPrice, p.CurrencyId })
                .Take(20)
                .ToList()
                .Select(p =>
                {
                    var text = QuoteText(p.Name, p.Supplier, currencies[p.CurrencyId], p.UnitPrice);
                    return new LookupItem<QuoteNoteFormData>(new Reference(p.Id, text), text, p.Code);
                });
        }

        /// <summary>A price as the Quote field reads it: "Lift motor 24 V · Northgate Drives · USD 96.00" (Prices fills it so too).</summary>
        public static string QuoteText(string item, string supplier, Currency currency, decimal unitPrice) =>
            $"{item} · {supplier} · {currency.Code} {Money.PriceText(unitPrice, currency)}";
    }
}
