using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.CompanyCard
{
    public sealed partial class CompanyCardProcess
    {
        /// <summary>
        /// "Company" --Save-->: the company with the code on the page is added, changed or removed from use (its orders stay).
        /// A known code saves only the form opened for it (OpenedCompany, which choosing the code from the list fills with the
        /// company's Id - RecordForms): a code typed over an empty form, or over another company's, would wipe that company's
        /// people and addresses, so it is refused with what to do. Removed only when Remove from use was confirmed on the page
        /// (the package's one way, as Item and Warehouses: the confirmation alone sets the value Save reads) - unconfirmed it
        /// stays in use. Our own company is saved as what it is (not a customer or a supplier by force) and never removed. A
        /// removed company is put back in use by unticking the box. Its people and addresses are saved as the tables say
        /// (<see cref="CompanyCardRules"/>): an address that changed is a new address row - the old one stays on the documents
        /// that have it.
        /// </summary>
        [Action("1225b655-0ee6-430c-bd52-d865375830f5")] // the action's Id (TemplateWorkflowStepActions.Id): "Company" -> "Save"
        public ActionResult SaveCompanyOnSave(ActionRequest<CompanyCardFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var form = request.Form;
            var code = form.CompanyCode?.Trim() ?? "";
            if (code.Length == 0)
                return ActionResult.Reject("Give the company a code.");
            if (code.Length > CompanyCardRules.CodeLength)
                return ActionResult.Reject($"A company's code is at most {CompanyCardRules.CodeLength} characters.");
            var companies = data.Set<Company>();
            var company = FindByCode(data, code);
            if (company is not null && !RecordForms.IsOpened(form.OpenedCompany, company.Id))
                return ActionResult.Reject($"{company.Code} is a company already. Choose it from the Code list to open it, then change it and save.");

            if (form.RemoveFromUse == true)
            {
                if (company is null)
                    return ActionResult.Reject($"There is no company with the code {code} to remove.");
                if (company.IsDeleted)
                    return ActionResult.Continue(); // it stays removed from use: untick the box to put it back
                if (company.IsOwnCompany)
                    return ActionResult.Reject("This is our own company: it stays in use.");
                company.IsDeleted = true;
                companies.Update(company);
                return ActionResult.Continue();
            }

            var name = CompanyCardRules.Blank(form.CompanyName);
            if (name is null)
                return ActionResult.Reject("Give the company a name.");
            if (name.Length > CompanyCardRules.NameLength)
                return ActionResult.Reject($"A company's name is at most {CompanyCardRules.NameLength} characters.");
            var own = company?.IsOwnCompany == true;
            if (!own && form.Customer != true && form.Supplier != true)
                return ActionResult.Reject("A company is a customer, a supplier or both: tick at least one.");
            var tooLong = Longer("Phone", form.Phone, CompanyCardRules.PhoneLength) ?? Longer("E-mail", form.Email, CompanyCardRules.EmailLength)
                ?? Longer("Tax number", form.TaxNumber, CompanyCardRules.TaxNumberLength) ?? Longer("Tax office", form.TaxOffice, CompanyCardRules.TaxOfficeLength)
                ?? Longer("Website", form.Website, CompanyCardRules.WebsiteLength);
            if (tooLong is not null)
                return ActionResult.Reject(tooLong);
            if (form.PaymentDays is < 0 or > int.MaxValue)
                return ActionResult.Reject("Terms and prices: give the payment term in days, 0 or more.");
            var ownerId = form.OwnerId;
            if (ownerId is not null && !context.Query<User>().Any(u => u.Id == ownerId && !u.IsDeleted))
                return ActionResult.Reject("Owner: choose a person from the list.");
            var listId = form.PriceListId;
            if (listId is Guid chosenList && !PriceListUse.IsInUse(data, chosenList))
                return ActionResult.Reject("Terms and prices: choose a price list from the list.");
            var parentId = form.ParentCompanyId;
            if (parentId is not null && (parentId == company?.Id || !data.Query<Company>().Any(c => c.Id == parentId && !c.IsDeleted)))
                return ActionResult.Reject("Registration and group: choose another company in use as the parent company.");
            var (people, peopleProblem) = CompanyCardRules.ReadContacts(form.Contacts);
            if (peopleProblem is not null)
                return ActionResult.Reject(peopleProblem);
            var countries = data.Query<Country>().ToList();
            var (addresses, addressProblem) = CompanyCardRules.ReadAddresses(form.Addresses, text =>
                countries.FirstOrDefault(c => string.Equals(c.Code, text, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(c.Name, text, StringComparison.OrdinalIgnoreCase))?.Id);
            if (addressProblem is not null)
                return ActionResult.Reject(addressProblem);

            var added = company is null;
            company ??= new Company { Code = code };
            company.Name = name;
            company.IsCustomer = form.Customer == true;
            company.IsSupplier = form.Supplier == true;
            company.Phone = CompanyCardRules.Blank(form.Phone);
            company.Email = CompanyCardRules.Blank(form.Email);
            company.TaxNumber = CompanyCardRules.Blank(form.TaxNumber);
            company.TaxOffice = CompanyCardRules.Blank(form.TaxOffice);
            company.Website = CompanyCardRules.Blank(form.Website);
            company.OwnerUserId = ownerId;
            company.PaymentDays = form.PaymentDays is long days ? (int)days : null;
            company.PriceListId = listId;
            company.ParentCompanyId = parentId;
            company.IsDeleted = false; // saved without removing: in use (a removed one comes back)
            if (added)
                company = companies.Add(company);
            else
                companies.Update(company);

            SavePeople(context, company.Id, people);
            SaveAddresses(data, company.Id, addresses);
            return ActionResult.Continue();
        }

        // The company's people as the table says: a row keeps the saved person of its name (their e-mail, phone, title, main and
        // left as typed); a new name is a new person; a saved person no row keeps goes - or, when a document points to them, is
        // marked as left. The main contact changes last (at most one among those still there).
        private static void SavePeople(IFlowContext context, Guid companyId, IReadOnlyList<ContactDraft> people)
        {
            var data = context.Data;
            var today = context.UtcNow.Date;
            var current = (from l in data.Query<CompanyContact>()
                           where l.CompanyId == companyId
                           join c in data.Query<Contact>() on l.ContactId equals c.Id
                           select new { l.Id, l.ContactId, c.FirstName, c.LastName, l.IsPrimary, l.LeftAt })
                .ToList();
            var used = UsedContacts(context, companyId);
            var plan = CompanyCardRules.PlanContacts(
                current.Select(c => new ContactLink(c.Id, c.ContactId, CompanyRecords.NameOf(c.FirstName, c.LastName), c.IsPrimary, c.LeftAt,
                    used.Contains(c.ContactId))).ToList(),
                people);
            var links = data.Set<CompanyContact>();
            var contacts = data.Set<Contact>();

            // The main contact first stops being it where it no longer is (one main among those still there).
            var stillMain = plan.Keep.Where(k => k.Draft.IsMain && !k.Draft.HasLeft).Select(k => k.Link.LinkId).ToHashSet();
            foreach (var link in current.Where(c => c.IsPrimary && !stillMain.Contains(c.Id)))
                if (links.Find(link.Id) is { } row)
                {
                    row.IsPrimary = false;
                    links.Update(row);
                }
            foreach (var gone in plan.Remove)
                links.Remove(gone.LinkId);
            foreach (var left in plan.Leave)
                if (links.Find(left.LinkId) is { } row && row.LeftAt is null)
                {
                    row.LeftAt = today;
                    links.Update(row);
                }
            foreach (var (link, draft) in plan.Keep)
            {
                if (contacts.Find(link.ContactId) is { } person)
                {
                    var (first, last) = CompanyCardRules.SplitName(draft.Name);
                    person.FirstName = first;
                    person.LastName = last;
                    person.Email = draft.Email;
                    person.Phone = draft.Phone;
                    contacts.Update(person);
                }
                if (links.Find(link.LinkId) is { } row)
                {
                    row.JobTitle = draft.Title;
                    row.IsPrimary = draft.IsMain && !draft.HasLeft;
                    row.LeftAt = draft.HasLeft ? row.LeftAt ?? today : null;
                    links.Update(row);
                }
            }
            foreach (var draft in plan.Add)
            {
                var (first, last) = CompanyCardRules.SplitName(draft.Name);
                var person = contacts.Add(new Contact { FirstName = first, LastName = last, Email = draft.Email, Phone = draft.Phone });
                links.Add(new CompanyContact
                {
                    CompanyId = companyId,
                    ContactId = person.Id,
                    JobTitle = draft.Title,
                    IsPrimary = draft.IsMain && !draft.HasLeft,
                    LeftAt = draft.HasLeft ? today : null
                });
            }
        }

        // The company's people a record points to (a sale, a purchase, an opportunity, an activity, a lead it came from): they
        // are never taken off the company, only marked as left.
        private static HashSet<Guid> UsedContacts(IFlowContext context, Guid companyId)
        {
            var data = context.Data;
            var used = new HashSet<Guid>();
            used.UnionWith(data.Query<Inventory.Sale>().Where(s => s.CompanyId == companyId && s.ContactId != null).Select(s => s.ContactId!.Value).ToList());
            used.UnionWith(data.Query<Inventory.Purchase>().Where(p => p.CompanyId == companyId && p.ContactId != null).Select(p => p.ContactId!.Value).ToList());
            used.UnionWith(data.Query<Opportunity>().Where(o => o.CompanyId == companyId && o.ContactId != null).Select(o => o.ContactId!.Value).ToList());
            used.UnionWith(data.Query<CompanyActivity>().Where(a => a.CompanyId == companyId && a.ContactId != null).Select(a => a.ContactId!.Value).ToList());
            used.UnionWith(data.Query<Lead>().Where(l => l.ConvertedCompanyId == companyId && l.ConvertedContactId != null).Select(l => l.ConvertedContactId!.Value).ToList());
            return used;
        }

        // The company's addresses as the table says (CompanyCardRules.PlanAddresses): links no row keeps go - the address rows
        // stay, documents keep them -; a changed or new address is a new address row; each kind's default is its first row. The
        // defaults change before the new links come, so a kind never has two.
        private static void SaveAddresses(IProcessData data, Guid companyId, IReadOnlyList<AddressDraft> addresses)
        {
            var current = (from l in data.Query<CompanyAddress>()
                           where l.CompanyId == companyId
                           join a in data.Query<Address>() on l.AddressId equals a.Id
                           select new { l.Id, l.AddressId, l.Kind, l.IsDefault, a.AddressLine, a.City, a.PostalCode, a.Region, a.CountryId })
                .ToList();
            var plan = CompanyCardRules.PlanAddresses(
                current.Select(c => new AddressLink(c.Id, c.AddressId, c.Kind, c.IsDefault, c.AddressLine, c.City, c.PostalCode, c.Region, c.CountryId)).ToList(),
                addresses);
            var links = data.Set<CompanyAddress>();
            var rows = data.Set<Address>();
            foreach (var gone in plan.Remove)
                links.Remove(gone);
            foreach (var (link, isDefault) in plan.Keep.Where(k => k.Link.IsDefault && !k.IsDefault).Concat(plan.Keep.Where(k => !k.Link.IsDefault && k.IsDefault)))
                if (links.Find(link.LinkId) is { } row)
                {
                    row.IsDefault = isDefault;
                    links.Update(row);
                }
            foreach (var (draft, isDefault) in plan.Add)
            {
                var address = rows.Add(new Address
                {
                    AddressLine = draft.Street,
                    City = draft.City,
                    PostalCode = draft.PostalCode,
                    Region = draft.Region,
                    CountryId = draft.CountryId
                });
                links.Add(new CompanyAddress { CompanyId = companyId, AddressId = address.Id, Kind = draft.Kind, IsDefault = isDefault });
            }
        }

        // A text longer than its column, as a sentence naming the field; null when it fits.
        private static string? Longer(string field, string? text, int length) =>
            CompanyCardRules.Blank(text) is { } kept && kept.Length > length ? $"{field}: at most {length} characters." : null;
    }
}
