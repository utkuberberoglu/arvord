using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A person at a company as the pages show them (<see cref="CompanyContact"/> + <see cref="Contact"/>): the link, their
    /// name, title there, own e-mail and phone, whether they are the main contact and when they left (null: still there).
    /// </summary>
    public sealed record CompanyPerson(Guid LinkId, Guid CompanyId, Guid ContactId, string Name, string? Title, string? Email,
        string? Phone, bool IsMain, DateTime? LeftAt, bool IsRemoved)
    {
        public bool HasLeft => LeftAt is not null;

        /// <summary>Still there and in use: one a new document may name (a contact choice).</summary>
        public bool IsCurrent => !HasLeft && !IsRemoved;
    }

    /// <summary>
    /// An address of a company as the pages show it (<see cref="CompanyAddress"/> + <see cref="Address"/>): the link, what it is
    /// for, whether it is the default for that, the address row (never changed in place) and its country.
    /// </summary>
    public sealed record CompanyPlace(Guid LinkId, Guid CompanyId, CompanyAddressKind Kind, bool IsDefault, Address Address,
        string CountryCode, string CountryName)
    {
        /// <summary>The address on one line ("2 Wharf Lane, Bristol BS1 6RT, United Kingdom").</summary>
        public string Text => CompanyRecords.AddressText(Address, CountryName);
    }

    /// <summary>
    /// A company's people and addresses read the one way the package's pages need them (user decisions 2026-10-26: people
    /// through CompanyContact, addresses through CompanyAddress; an address row never changes) - the Company page, and the
    /// contact and address choices of Buy and Sale - and an address written on one line (a warehouse's too). Reads only.
    /// </summary>
    public static class CompanyRecords
    {
        /// <summary>The people of these companies: those still there first, the main contact first, then by name.</summary>
        public static List<CompanyPerson> PeopleOf(IProcessData data, IReadOnlyCollection<Guid> companyIds)
        {
            var ids = companyIds.Distinct().ToList();
            if (ids.Count == 0)
                return [];
            return (from l in data.Query<CompanyContact>()
                    where ids.Contains(l.CompanyId)
                    join c in data.Query<Contact>() on l.ContactId equals c.Id
                    select new { l.Id, l.CompanyId, l.ContactId, c.FirstName, c.LastName, l.JobTitle, c.Email, c.Phone, l.IsPrimary, l.LeftAt, c.IsDeleted })
                .ToList()
                .Select(r => new CompanyPerson(r.Id, r.CompanyId, r.ContactId, NameOf(r.FirstName, r.LastName), r.JobTitle, r.Email, r.Phone,
                    r.IsPrimary, r.LeftAt, r.IsDeleted))
                .OrderBy(p => p.HasLeft)
                .ThenByDescending(p => p.IsMain)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// A company's people a document may name now (still there, in use) whose name holds what is typed, the main contact
        /// first: the Contact choice of Buy and Sale, each with its title ("Main contact · Procurement lead").
        /// </summary>
        public static IEnumerable<LookupItem<TForm>> ContactChoices<TForm>(IProcessData data, Guid companyId, string typed) where TForm : class
        {
            var q = typed.Trim();
            return PeopleOf(data, [companyId])
                .Where(p => p.IsCurrent && (q == "" || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .Select(p => new LookupItem<TForm>(new Reference(p.ContactId, p.Name), p.Name,
                    p.IsMain ? (string.IsNullOrWhiteSpace(p.Title) ? "Main contact" : $"Main contact · {p.Title.Trim()}") : p.Title))
                .ToList();
        }

        /// <summary>The addresses of these companies: by kind (billing, shipping, other), the default of each first, then the oldest.</summary>
        public static List<CompanyPlace> PlacesOf(IProcessData data, IReadOnlyCollection<Guid> companyIds)
        {
            var ids = companyIds.Distinct().ToList();
            if (ids.Count == 0)
                return [];
            var links = data.Query<CompanyAddress>().Where(l => ids.Contains(l.CompanyId)).ToList();
            if (links.Count == 0)
                return [];
            var addressIds = links.Select(l => l.AddressId).Distinct().ToList();
            var addresses = data.Query<Address>().Where(a => addressIds.Contains(a.Id)).ToList().ToDictionary(a => a.Id);
            var countryIds = addresses.Values.Select(a => a.CountryId).Distinct().ToList();
            var countries = data.Query<Country>().Where(c => countryIds.Contains(c.Id)).ToList().ToDictionary(c => c.Id);
            return links
                .Where(l => addresses.ContainsKey(l.AddressId))
                .Select(l =>
                {
                    var address = addresses[l.AddressId];
                    var country = countries.GetValueOrDefault(address.CountryId);
                    return new CompanyPlace(l.Id, l.CompanyId, l.Kind, l.IsDefault, address, country?.Code ?? "", country?.Name ?? "");
                })
                .OrderBy(p => p.Kind)
                .ThenByDescending(p => p.IsDefault)
                .ThenBy(p => p.Address.CreatedAt)
                .ToList();
        }

        /// <summary>The address used for a kind when none is chosen: the company's default of that kind, else its first of that kind; null when it has none.</summary>
        public static CompanyPlace? DefaultOf(IEnumerable<CompanyPlace> places, Guid companyId, CompanyAddressKind kind) =>
            places.Where(p => p.CompanyId == companyId && p.Kind == kind).OrderByDescending(p => p.IsDefault).FirstOrDefault();

        /// <summary>The company's main contact still there; null when it has none.</summary>
        public static CompanyPerson? MainOf(IEnumerable<CompanyPerson> people, Guid companyId) =>
            people.FirstOrDefault(p => p.CompanyId == companyId && p.IsMain && p.IsCurrent);

        /// <summary>A person's name as people read it: the first name and the last ("Laura Chen"); the last alone when there is no first.</summary>
        public static string NameOf(string? firstName, string? lastName) =>
            string.Join(" ", new[] { firstName?.Trim(), lastName?.Trim() }.Where(p => !string.IsNullOrEmpty(p)));

        /// <summary>
        /// An address on one line: the street, the district, the city with its postcode, the region, the country - those given
        /// ("Unit 4, Brookside Park, Leeds LS9 0PQ"; countryName null: without the country).
        /// </summary>
        public static string AddressText(Address address, string? countryName) =>
            string.Join(", ", new[]
            {
                address.AddressLine?.Trim(),
                address.District?.Trim(),
                $"{address.City?.Trim()} {address.PostalCode?.Trim()}".Trim(),
                address.Region?.Trim(),
                countryName?.Trim()
            }.Where(p => !string.IsNullOrEmpty(p)));

        /// <summary>What a kind of address is called on the pages: "Billing", "Shipping", "Other".</summary>
        public static string KindText(CompanyAddressKind kind) => kind.ToString();
    }
}
