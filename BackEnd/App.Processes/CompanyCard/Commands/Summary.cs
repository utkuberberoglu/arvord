using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.CompanyCard
{
    public sealed partial class CompanyCardProcess
    {
        /// <summary>
        /// What the Company page shows beside its fields, worked out here (page.js only draws it): each closed section's values
        /// read back in its title, as typed so far ("3 · Laura Chen is the main contact"; "None" when empty), and Remove from
        /// use for a company already saved (null for a new one) - whether it is removed already, why it cannot go (our own
        /// company: the line says why and there is no box) and the confirmation's sentence with what removing it touches (its
        /// open orders stay as they are).
        /// </summary>
        [Command("summary", ReadOnly = true)]
        public object Summary(CommandRequest<CompanyCardFormData> request)
        {
            var form = request.Form;
            var company = FindByCode(request.Context.Data, form.CompanyCode);
            return new
            {
                Contacts = ContactsSummary(form.Contacts),
                Addresses = AddressesSummary(form.Addresses),
                Terms = TermsSummary(form),
                Registration = RegistrationSummary(form),
                Removal = company is null ? null : new
                {
                    Removed = company.IsDeleted,
                    Problem = company.IsOwnCompany ? "This is our own company: it stays in use." : null,
                    Confirm = $"Remove {company.Name} from use? {OpenOrders(request.Context, company.Id)} Removed, it can't be chosen on new orders any more; its orders and history stay."
                }
            };
        }

        /// <summary>"Contacts" read back: how many, and who the main contact is ("3 · Laura Chen is the main contact"); "None".</summary>
        public static string ContactsSummary(IEnumerable<CompanyCardFormData.ContactsRow>? rows)
        {
            var people = (rows ?? []).Where(r => !string.IsNullOrWhiteSpace(r.Name)).ToList();
            if (people.Count == 0)
                return "None";
            var main = people.FirstOrDefault(r => r.IsMain == true && r.HasLeft != true);
            return main is null ? $"{people.Count}" : $"{people.Count} · {main.Name!.Trim()} is the main contact";
        }

        /// <summary>"Addresses" read back: the first of each kind ("Billing 18 Harbour Road, Bristol BS1 4QA · Shipping 2 Wharf Lane, Bristol BS1 6RT"); "None".</summary>
        public static string AddressesSummary(IEnumerable<CompanyCardFormData.AddressesRow>? rows)
        {
            var parts = (rows ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r.Street) && CompanyCardRules.KindOf(r.Kind) is not null)
                .GroupBy(r => CompanyCardRules.KindOf(r.Kind)!.Value)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var first = g.First();
                    var place = string.Join(", ", new[] { first.Street?.Trim(), $"{first.City?.Trim()} {first.PostalCode?.Trim()}".Trim() }
                        .Where(p => !string.IsNullOrEmpty(p)));
                    return $"{CompanyRecords.KindText(g.Key)} {place}";
                })
                .ToList();
            return parts.Count == 0 ? "None" : string.Join(" · ", parts);
        }

        /// <summary>"Terms and prices" read back: "45 days · Trade partners price list"; "None".</summary>
        public static string TermsSummary(CompanyCardFormData form)
        {
            var parts = new List<string>();
            if (form.PaymentDays is long days)
                parts.Add(days == 1 ? "1 day" : $"{days} days");
            if (form.PriceList is { } list)
                parts.Add($"{list.Text} price list");
            return parts.Count == 0 ? "None" : string.Join(" · ", parts);
        }

        /// <summary>"Registration and group" read back: "Tax no. GB 482 1173 09 · Bristol tax office · harborview.example.com · part of Harborview Holdings"; "None".</summary>
        public static string RegistrationSummary(CompanyCardFormData form)
        {
            var parts = new List<string>();
            if (CompanyCardRules.Blank(form.TaxNumber) is { } number)
                parts.Add("Tax no. " + number);
            if (CompanyCardRules.Blank(form.TaxOffice) is { } office)
                parts.Add(office + " tax office");
            if (CompanyCardRules.Blank(form.Website) is { } website)
                parts.Add(website);
            if (form.ParentCompany is { } parent)
                parts.Add("part of " + parent.Text);
            return parts.Count == 0 ? "None" : string.Join(" · ", parts);
        }

        // What removing a company touches: its open orders (sales and purchases still running) stay as they are.
        private static string OpenOrders(IFlowContext context, Guid companyId)
        {
            var data = context.Data;
            var running = context.Query<WorkflowInstance>().Where(r => r.Status == ProcessStatus.Running);
            var sales = (from o in data.Query<Inventory.Sale>()
                         where o.CompanyId == companyId
                         join r in running on o.Id equals r.Id
                         select r.RequestNumber).ToList();
            var purchases = (from o in data.Query<Inventory.Purchase>()
                             where o.CompanyId == companyId
                             join r in running on o.Id equals r.Id
                             select r.RequestNumber).ToList();
            var orders = sales.Order().Select(n => $"sale No. {n}").Concat(purchases.Order().Select(n => $"purchase No. {n}")).ToList();
            return orders.Count == 0 ? "It has no open orders." : $"Its open orders stay as they are: {string.Join(", ", orders)}.";
        }
    }
}
