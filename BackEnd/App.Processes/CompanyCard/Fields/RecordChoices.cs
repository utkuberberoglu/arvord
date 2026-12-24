using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.CompanyCard
{
    public sealed partial class CompanyCardProcess
    {
        /// <summary>"Owner": the people with this name or e-mail (who looks after the company).</summary>
        [Lookup("cbc07b69-532c-4a00-b033-60c1b270eb42")] // the field's Id (TemplateWorkflowFields.Id): "Owner"
        public IEnumerable<LookupItem<CompanyCardFormData>> OwnerChoices(LookupRequest<CompanyCardFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Query<User>()
                .Where(u => !u.IsDeleted && (q == "" || u.FirstName.Contains(q) || u.LastName.Contains(q) || u.Email.Contains(q)))
                .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
                .Take(20)
                .ToList()
                .Select(u => new LookupItem<CompanyCardFormData>(new Reference(u.Id, $"{u.FirstName} {u.LastName}"), $"{u.FirstName} {u.LastName}", u.Email));
        }

        /// <summary>"Price list": the price lists in use (the sale prices the company gets), with their currency.</summary>
        [Lookup("5dd7f145-d2c0-40c2-8835-4d0c0424576f")] // the field's Id (TemplateWorkflowFields.Id): "Price list"
        public IEnumerable<LookupItem<CompanyCardFormData>> PriceListChoices(LookupRequest<CompanyCardFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            return (from p in data.Query<PriceList>()
                    where !p.IsDeleted && (q == "" || p.Name.Contains(q))
                    join c in data.Query<Currency>() on p.CurrencyId equals c.Id
                    orderby p.Name
                    select new { p.Id, p.Name, c.Code })
                .ToList()
                .Select(p => new LookupItem<CompanyCardFormData>(new Reference(p.Id, p.Name), p.Name, p.Code));
        }

        /// <summary>"Parent company": the companies in use with this code or name, this one left out (its group's company).</summary>
        [Lookup("3fbf5a2c-e4a2-4fd6-a48c-01b3207d6110")] // the field's Id (TemplateWorkflowFields.Id): "Parent company"
        public IEnumerable<LookupItem<CompanyCardFormData>> ParentCompanyChoices(LookupRequest<CompanyCardFormData> request)
        {
            var q = request.Query.Trim();
            var code = request.Form.CompanyCode?.Trim() ?? "";
            return request.Context.Data.Query<Company>()
                .Where(c => !c.IsDeleted && c.Code != code && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(ItemChoices.Listed)
                .ToList()
                .Select(c => new LookupItem<CompanyCardFormData>(new Reference(c.Id, c.Name), c.Name, c.Code));
        }

        /// <summary>"Addresses" / "Kind": what an address is for - Billing, Shipping or Other.</summary>
        [Lookup("d1dc3091-f10e-446f-ab8b-dda1e1223829")] // the column's Id (TemplateWorkflowFields.Id): "Addresses" / "Kind"
        public IEnumerable<LookupItem<CompanyCardFormData>> AddressKindChoices(LookupRequest<CompanyCardFormData> request) =>
            Enum.GetValues<CompanyAddressKind>().Select(k => new LookupItem<CompanyCardFormData>(CompanyRecords.KindText(k), CompanyRecords.KindText(k)));

        /// <summary>"Addresses" / "Country": the countries with this code or name (the ISO list); the cell keeps the code.</summary>
        [Lookup("60dc9c33-4a0a-4585-ad93-ea0159de9aa3")] // the column's Id (TemplateWorkflowFields.Id): "Addresses" / "Country"
        public IEnumerable<LookupItem<CompanyCardFormData>> CountryChoices(LookupRequest<CompanyCardFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Country>()
                .Where(c => q == "" || c.Code.Contains(q) || c.Name.Contains(q))
                .OrderBy(c => c.Name)
                .Take(ItemChoices.Listed)
                .ToList()
                .Select(c => new LookupItem<CompanyCardFormData>(c.Code, c.Name, c.Code));
        }
    }
}
