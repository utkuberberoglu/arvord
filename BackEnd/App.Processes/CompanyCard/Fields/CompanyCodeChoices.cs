using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.CompanyCard
{
    public sealed partial class CompanyCardProcess
    {
        /// <summary>
        /// "Code": the companies with this code or name - the exact code first, those in use before the ones removed from use (to
        /// put one back). Choosing one fills the whole form with it: every field, its people and its addresses - empty where it
        /// has nothing, so nothing of the company chosen before stays -, Remove from use as it is now (ticked only for a removed
        /// one: removing needs the page's confirmation again) and the hidden Opened company with its Id, so Save knows the form
        /// is this company's (RecordForms).
        /// </summary>
        [Lookup("a1affeaa-955e-4690-92ca-41c9dd69aa18")] // the field's Id (TemplateWorkflowFields.Id): "Code"
        public IEnumerable<LookupItem<CompanyCardFormData>> CompanyCodeChoices(LookupRequest<CompanyCardFormData> request)
        {
            var q = request.Query.Trim();
            var context = request.Context;
            var data = context.Data;
            var companies = data.Query<Company>()
                .Where(c => q == "" || c.Code.Contains(q) || c.Name.Contains(q))
                .OrderBy(c => c.Code == q ? 0 : 1).ThenBy(c => c.IsDeleted).ThenBy(c => c.Code)
                .Take(ItemChoices.Listed)
                .ToList();
            var ids = companies.Select(c => c.Id).ToList();
            var people = CompanyRecords.PeopleOf(data, ids).Where(p => !p.IsRemoved).ToLookup(p => p.CompanyId);
            var places = CompanyRecords.PlacesOf(data, ids).ToLookup(p => p.CompanyId);
            var listIds = companies.Where(c => c.PriceListId != null).Select(c => c.PriceListId!.Value).Distinct().ToList();
            var lists = listIds.Count == 0 ? new Dictionary<Guid, string>()
                : data.Query<PriceList>().Where(p => listIds.Contains(p.Id)).ToList().ToDictionary(p => p.Id, p => p.Name);
            var parentIds = companies.Where(c => c.ParentCompanyId != null).Select(c => c.ParentCompanyId!.Value).Distinct().ToList();
            var parents = parentIds.Count == 0 ? new Dictionary<Guid, string>()
                : data.Query<Company>().Where(c => parentIds.Contains(c.Id)).ToList().ToDictionary(c => c.Id, c => c.Name);
            return companies.Select(c =>
            {
                var owner = c.OwnerUserId is Guid user ? context.Organization.FindPerson(user) : null;
                return new LookupItem<CompanyCardFormData>(c.Code, c.Code, c.IsDeleted ? $"{c.Name} · removed from use" : c.Name)
                    .Fill(f => f.CompanyName, c.Name)
                    .Fill(f => f.Owner, owner is null ? null : new Reference(owner.Id, owner.Name))
                    .Fill(f => f.Phone, c.Phone)
                    .Fill(f => f.Email, c.Email)
                    .Fill(f => f.Customer, c.IsCustomer)
                    .Fill(f => f.Supplier, c.IsSupplier)
                    .Fill(f => f.Contacts, people[c.Id].Select(p => new CompanyCardFormData.ContactsRow
                    {
                        Name = p.Name, Title = p.Title, Email = p.Email, Phone = p.Phone, IsMain = p.IsMain, HasLeft = p.HasLeft
                    }).ToList())
                    .Fill(f => f.Addresses, places[c.Id].Select(p => new CompanyCardFormData.AddressesRow
                    {
                        Kind = CompanyRecords.KindText(p.Kind), Street = p.Address.AddressLine, City = p.Address.City,
                        PostalCode = p.Address.PostalCode, Region = p.Address.Region, Country = p.CountryCode
                    }).ToList())
                    .Fill(f => f.PaymentDays, c.PaymentDays is int days ? (long?)days : null)
                    .Fill(f => f.PriceList, c.PriceListId is Guid list && lists.TryGetValue(list, out var listName) ? new Reference(list, listName) : null)
                    .Fill(f => f.TaxNumber, c.TaxNumber)
                    .Fill(f => f.TaxOffice, c.TaxOffice)
                    .Fill(f => f.Website, c.Website)
                    .Fill(f => f.ParentCompany, c.ParentCompanyId is Guid parent && parents.TryGetValue(parent, out var parentName) ? new Reference(parent, parentName) : null)
                    .Fill(f => f.RemoveFromUse, c.IsDeleted)
                    .Fill(f => f.OpenedCompany, RecordForms.Opened(c.Id));
            }).ToList();
        }
    }
}
