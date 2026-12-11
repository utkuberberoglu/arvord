using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>
        /// "Supplier": the active suppliers with this code or name. Choosing one fills what the company says: its main
        /// contact (still there), its payment term and - when it has a price list - that list's currency.
        /// </summary>
        [Lookup("45fe81c6-9d1a-57cb-9a30-9e939b18f0b6")] // the field's Id (TemplateWorkflowFields.Id): "Supplier"
        public IEnumerable<LookupItem<PurchaseFormData>> SupplierChoices(LookupRequest<PurchaseFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var companies = data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsSupplier && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(20)
                .ToList();
            var ids = companies.Select(c => c.Id).ToList();
            var people = CompanyRecords.PeopleOf(data, ids);
            var listIds = companies.Where(c => c.PriceListId != null).Select(c => c.PriceListId!.Value).Distinct().ToList();
            var currencyOfList = listIds.Count == 0
                ? new Dictionary<Guid, string>()
                : (from l in data.Query<PriceList>()
                   where listIds.Contains(l.Id)
                   join cu in data.Query<Currency>() on l.CurrencyId equals cu.Id
                   where !cu.IsDeleted
                   select new { l.Id, cu.Code }).ToList().ToDictionary(l => l.Id, l => l.Code);
            foreach (var company in companies)
            {
                var choice = new LookupItem<PurchaseFormData>(new Reference(company.Id, company.Name), company.Name, company.Code);
                var main = CompanyRecords.MainOf(people, company.Id);
                choice.Fill(f => f.Contact, main is null ? null : new Reference(main.ContactId, main.Name));
                choice.Fill(f => f.PaymentDays, (long?)company.PaymentDays);
                if (company.PriceListId is Guid list && currencyOfList.TryGetValue(list, out var code))
                    choice.Fill(f => f.Currency, code);
                yield return choice;
            }
        }

        /// <summary>"Contact": the chosen supplier's people still there, the main contact first (the package's one contact choice).</summary>
        [Lookup("f39c8539-a760-43b5-96cb-483c2aaa4e5f")] // the field's Id (TemplateWorkflowFields.Id): "Contact"
        public IEnumerable<LookupItem<PurchaseFormData>> ContactChoices(LookupRequest<PurchaseFormData> request) =>
            request.Form.Supplier?.Id is Guid supplier
                ? CompanyRecords.ContactChoices<PurchaseFormData>(request.Context.Data, supplier, request.Query)
                : [];

        /// <summary>"Currency": the currencies in use whose code or name holds what is typed.</summary>
        [Lookup("f455bea6-81f6-520d-9c8d-5936bc165ffe")] // the field's Id (TemplateWorkflowFields.Id): "Currency"
        public IEnumerable<LookupItem<PurchaseFormData>> CurrencyChoices(LookupRequest<PurchaseFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Currency>()
                .Where(c => !c.IsDeleted && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Code)
                .ToList()
                .Select(c => new LookupItem<PurchaseFormData>(c.Code, c.Code, c.Name));
        }

        /// <summary>
        /// "Lines" -> "Item": a row's item by code or name (the package's one item choice). Choosing one fills its default tax
        /// (Tax and the hidden Tax Id; none when it has none in use) and empties the unit price, so the supplier's price for the
        /// row's quantity is taken (PurchaseLines.Work) rather than the one of the item the row had before.
        /// </summary>
        [Lookup("d2c624be-23f9-5b1c-b24d-181f23288183")] // the column's Id (TemplateWorkflowFields.Id): "Lines" -> "Item"
        public IEnumerable<LookupItem<PurchaseFormData>> LineItems(LookupRequest<PurchaseFormData> request) =>
            ItemChoices.For(request, new ItemColumns<PurchaseFormData.LinesRow>
            {
                Tax = r => r.Tax,
                TaxId = r => r.TaxId,
                UnitPrice = r => r.UnitPrice,
                Prices = _ => new Dictionary<Guid, decimal>()
            });

        /// <summary>"Lines" -> "Tax": the company's taxes in use (Inventory.Taxes); the cell shows the name, the row's hidden Tax Id gets the tax's Id.</summary>
        [Lookup("b5f3aad2-d430-4cd0-bd1f-f6cda755f2d2")] // the column's Id (TemplateWorkflowFields.Id): "Lines" -> "Tax"
        public IEnumerable<LookupItem<PurchaseFormData>> LineTaxChoices(LookupRequest<PurchaseFormData> request) =>
            Inventory.Taxes.LineChoices<PurchaseFormData, PurchaseFormData.LinesRow>(request, r => r.TaxId);
    }
}
