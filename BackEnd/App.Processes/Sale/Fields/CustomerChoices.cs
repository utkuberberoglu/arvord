using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>
        /// "Customer": the customers in use with this code or name. Choosing one fills what comes from the customer (EXPERIENCE.md
        /// "Sale"): the currency of its price list (when it has one), its main contact, its billing and shipping addresses (the
        /// default of each kind), its payment term - empty where it has none, so nothing of another customer stays - and each
        /// line's unit price from its price list where the list has the item.
        /// </summary>
        [Lookup("84e9f02a-66a2-580e-bb13-8670391789c1")] // the field's Id (TemplateWorkflowFields.Id): "Customer"
        public IEnumerable<LookupItem<SaleFormData>> CustomerChoices(LookupRequest<SaleFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var form = request.Form;
            var companies = data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsCustomer && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(ItemChoices.Listed)
                .ToList();
            var ids = companies.Select(c => c.Id).ToList();
            var people = CompanyRecords.PeopleOf(data, ids);
            var places = CompanyRecords.PlacesOf(data, ids);
            var items = ItemLines.ByCode(data, (form.Lines ?? []).Select(l => l.ItemCode));
            var choices = new List<LookupItem<SaleFormData>>();
            foreach (var company in companies)
            {
                var main = CompanyRecords.MainOf(people, company.Id);
                var billing = CompanyRecords.DefaultOf(places, company.Id, CompanyAddressKind.Billing);
                var shipping = CompanyRecords.DefaultOf(places, company.Id, CompanyAddressKind.Shipping);
                var choice = new LookupItem<SaleFormData>(new Reference(company.Id, company.Name), company.Name, company.Code)
                    .Fill(f => f.Contact, main is null ? null : new Reference(main.ContactId, main.Name))
                    .Fill(f => f.BillingAddress, billing is null ? null : new Reference(billing.Address.Id, billing.Text))
                    .Fill(f => f.ShippingAddress, shipping is null ? null : new Reference(shipping.Address.Id, shipping.Text))
                    .Fill(f => f.PaymentDays, company.PaymentDays is int days ? (long?)days : null);
                var currency = SalePrices.ListCurrency(data, company.Id);
                if (currency is not null)
                    choice.Fill(f => f.Currency, currency);
                if (Repriced(data, company.Id, currency ?? form.Currency, form, items) is { } lines)
                    choice.Fill(f => f.Lines, lines);
                choices.Add(choice);
            }
            return choices;
        }

        // The lines with the customer's list prices where its list has the item (the other cells as typed); null when no price changes.
        private static List<SaleFormData.LinesRow>? Repriced(IProcessData data, Guid customerId, string? currency, SaleFormData form,
            IReadOnlyDictionary<string, Item> items)
        {
            if (form.Lines is not { Count: > 0 } rows || items.Count == 0)
                return null;
            var prices = SalePrices.For(data, customerId, currency, items.Values.Select(i => i.Id).ToList());
            if (prices.Count == 0)
                return null;
            var changed = false;
            var lines = rows.Select(r =>
            {
                var copy = new SaleFormData.LinesRow
                {
                    ItemCode = r.ItemCode, ItemName = r.ItemName, Quantity = r.Quantity, Unit = r.Unit, UnitPrice = r.UnitPrice,
                    DiscountPercent = r.DiscountPercent, Tax = r.Tax, TaxId = r.TaxId, Amount = r.Amount, Ready = r.Ready, State = r.State
                };
                if (r.ItemCode?.Trim() is { Length: > 0 } code && items.TryGetValue(code, out var item)
                    && prices.TryGetValue(item.Id, out var price) && price != r.UnitPrice)
                {
                    copy.UnitPrice = price;
                    changed = true;
                }
                return copy;
            }).ToList();
            return changed ? lines : null;
        }
    }
}
