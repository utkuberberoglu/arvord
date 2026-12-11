using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Companies
{
    public sealed partial class CompaniesProcess
    {
        /// <summary>The list opens on every company in use.</summary>
        [Defaults]
        public void StartInUse(PageRequest<CompaniesFormData> request) => request.Form.Show ??= CompaniesFind.CustomersAndSuppliers;

        /// <summary>"Show": Customers and suppliers, Customers, Suppliers, Removed from use.</summary>
        [Lookup("d8a8021f-8b1c-4391-bb37-9465a613b1f6")] // the field's Id (TemplateWorkflowFields.Id): "Show"
        public IEnumerable<LookupItem<CompaniesFormData>> ShowChoices(LookupRequest<CompaniesFormData> request) =>
            CompaniesFind.ShowChoices.Select(s => new LookupItem<CompaniesFormData>(s, s));

        /// <summary>"Owner": the people with this name or e-mail (who looks after a company).</summary>
        [Lookup("661e30aa-d92e-4c82-a116-c8d04a95489a")] // the field's Id (TemplateWorkflowFields.Id): "Owner"
        public IEnumerable<LookupItem<CompaniesFormData>> OwnerChoices(LookupRequest<CompaniesFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Query<User>()
                .Where(u => !u.IsDeleted && (q == "" || u.FirstName.Contains(q) || u.LastName.Contains(q) || u.Email.Contains(q)))
                .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
                .Take(20)
                .ToList()
                .Select(u => new LookupItem<CompaniesFormData>(new Reference(u.Id, $"{u.FirstName} {u.LastName}"), $"{u.FirstName} {u.LastName}", u.Email));
        }
    }
}
