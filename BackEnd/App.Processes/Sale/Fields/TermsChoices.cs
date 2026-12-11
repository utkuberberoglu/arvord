using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>"Currency": the currencies in use (a choice, not free text), the default first.</summary>
        [Lookup("b1eee52b-958d-59b6-8557-0ecfc3756e3b")] // the field's Id (TemplateWorkflowFields.Id): "Currency"
        public IEnumerable<LookupItem<SaleFormData>> CurrencyChoices(LookupRequest<SaleFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Currency>()
                .Where(c => !c.IsDeleted && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .ToList()
                .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
                .Select(c => new LookupItem<SaleFormData>(c.Code, c.Code, c.Name));
        }

        /// <summary>"Contact": the customer's people still there, the main contact first (the package's one contact choice).</summary>
        [Lookup("b4f2e443-184a-4a07-96a2-73c01ee32df0")] // the field's Id (TemplateWorkflowFields.Id): "Contact"
        public IEnumerable<LookupItem<SaleFormData>> ContactChoices(LookupRequest<SaleFormData> request) =>
            request.Form.CustomerId is Guid customer
                ? CompanyRecords.ContactChoices<SaleFormData>(request.Context.Data, customer, request.Query)
                : [];

        /// <summary>"Billing address": the customer's addresses, its billing ones first (the default first).</summary>
        [Lookup("f2267f58-a597-44ee-89b6-3eeb05334592")] // the field's Id (TemplateWorkflowFields.Id): "Billing address"
        public IEnumerable<LookupItem<SaleFormData>> BillingAddressChoices(LookupRequest<SaleFormData> request) =>
            AddressChoices(request, CompanyAddressKind.Billing);

        /// <summary>"Shipping address": the customer's addresses, its shipping ones first (the default first).</summary>
        [Lookup("3ab5c9a1-bac4-436e-9637-1745456be158")] // the field's Id (TemplateWorkflowFields.Id): "Shipping address"
        public IEnumerable<LookupItem<SaleFormData>> ShippingAddressChoices(LookupRequest<SaleFormData> request) =>
            AddressChoices(request, CompanyAddressKind.Shipping);

        // The customer's addresses with this text, those of the kind first; the value is the address row (it never changes).
        private static IEnumerable<LookupItem<SaleFormData>> AddressChoices(LookupRequest<SaleFormData> request, CompanyAddressKind kind)
        {
            if (request.Form.CustomerId is not Guid customer)
                return [];
            var q = request.Query.Trim();
            return CompanyRecords.PlacesOf(request.Context.Data, [customer])
                .Where(p => q == "" || p.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Kind == kind ? 0 : 1)
                .ThenByDescending(p => p.IsDefault)
                .GroupBy(p => p.Address.Id)
                .Select(g => g.First())
                .Select(p => new LookupItem<SaleFormData>(new Reference(p.Address.Id, p.Text), p.Text,
                    p.IsDefault ? $"{CompanyRecords.KindText(p.Kind)}, default" : CompanyRecords.KindText(p.Kind)));
        }
    }
}
