using App.Processes.Inventory;

namespace App.Processes.CompanyCard
{
    /// <summary>A person as typed on the Company page: their name, title, e-mail, phone, main contact, left; the row (from 1).</summary>
    public sealed record ContactDraft(string Name, string? Title, string? Email, string? Phone, bool IsMain, bool HasLeft, int Row);

    /// <summary>A person as saved for the company: the link, the person, their name, main, when they left, and whether a document points to them.</summary>
    public sealed record ContactLink(Guid LinkId, Guid ContactId, string Name, bool IsMain, DateTime? LeftAt, bool IsUsed);

    /// <summary>
    /// What saving a company's people does: the saved people a row keeps (matched by name), the rows that are new people, and
    /// the saved people no row keeps - removed when nothing points to them, else marked as left (a document keeps its contact).
    /// </summary>
    public sealed record ContactPlan(List<(ContactLink Link, ContactDraft Draft)> Keep, List<ContactDraft> Add, List<ContactLink> Remove,
        List<ContactLink> Leave);

    /// <summary>An address as typed on the Company page: what it is for, the street, city, postcode, region, its country; the row (from 1).</summary>
    public sealed record AddressDraft(CompanyAddressKind Kind, string Street, string? City, string? PostalCode, string? Region, Guid CountryId, int Row);

    /// <summary>An address as saved for the company: the link, the address row, what it is for, whether it is the default for that, the address itself.</summary>
    public sealed record AddressLink(Guid LinkId, Guid AddressId, CompanyAddressKind Kind, bool IsDefault, string Street, string? City,
        string? PostalCode, string? Region, Guid CountryId);

    /// <summary>
    /// What saving a company's addresses does: the links no row keeps go (the address rows stay: documents keep them), the
    /// links a row keeps with whether each is its kind's default now, and the rows that are new addresses - a new address row
    /// each, never a change of an old one.
    /// </summary>
    public sealed record AddressPlan(List<Guid> Remove, List<(AddressLink Link, bool IsDefault)> Keep, List<(AddressDraft Draft, bool IsDefault)> Add);

    /// <summary>
    /// The Company page's rules that need no data (EXPERIENCE.md "Company"; user decisions 2026-10-26): a person's name split
    /// into first and last names; the people and the addresses tables read and checked; what a save does to the saved ones.
    /// An address row never changes in place: a changed address is a new row, the old one stays on the documents that have it;
    /// the first address of a kind in the table is that kind's default. Pure.
    /// </summary>
    public static class CompanyCardRules
    {
        // The columns' lengths (Company, Contact, CompanyContact; an address's are the Address model's own).
        public const int CodeLength = 50;
        public const int NameLength = 200;
        public const int TaxNumberLength = 50;
        public const int TaxOfficeLength = 100;
        public const int PhoneLength = 50;
        public const int EmailLength = 200;
        public const int WebsiteLength = 200;
        public const int PersonNameLength = 100;
        public const int TitleLength = 100;

        /// <summary>A name as one box holds it, split for the record: the last word is the last name, what comes before it the first name ("Mary Ann Smith": "Mary Ann", "Smith"); one word is a last name.</summary>
        public static (string? First, string Last) SplitName(string name)
        {
            var text = string.Join(" ", name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var space = text.LastIndexOf(' ');
            return space < 0 ? (null, text) : (text[..space], text[(space + 1)..]);
        }

        /// <summary>
        /// The people as typed, checked: empty rows are left out; each has a name, once (case does not matter), and fits its
        /// columns; at most one is the main contact among those still there, and one who left is not it. The first problem as a
        /// sentence, or null.
        /// </summary>
        public static (List<ContactDraft> People, string? Problem) ReadContacts(IEnumerable<CompanyCardFormData.ContactsRow>? rows)
        {
            var people = new List<ContactDraft>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var name = string.Join(" ", (row.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
                var title = Blank(row.Title);
                var email = Blank(row.Email);
                var phone = Blank(row.Phone);
                if (name.Length == 0 && title is null && email is null && phone is null && row.IsMain != true && row.HasLeft != true)
                    continue; // an empty row
                var where = $"Contacts, row {number}";
                if (name.Length == 0)
                    return Fail(people, $"{where}: give the person's name.");
                var (first, last) = SplitName(name);
                if (last.Length > PersonNameLength || (first?.Length ?? 0) > PersonNameLength)
                    return Fail(people, $"{where}: the name is too long.");
                if (title is { Length: > TitleLength })
                    return Fail(people, $"{where}: the title is at most {TitleLength} characters.");
                if (email is { Length: > EmailLength })
                    return Fail(people, $"{where}: the e-mail is at most {EmailLength} characters.");
                if (phone is { Length: > PhoneLength })
                    return Fail(people, $"{where}: the phone is at most {PhoneLength} characters.");
                if (people.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) is { } same)
                    return Fail(people, $"{where}: {name} is already on row {same.Row}; put each person on one row.");
                if (row.IsMain == true && row.HasLeft == true)
                    return Fail(people, $"{where}: {name} has left and cannot be the main contact.");
                people.Add(new ContactDraft(name, title, email, phone, row.IsMain == true, row.HasLeft == true, number));
            }
            if (people.Count(p => p.IsMain && !p.HasLeft) > 1)
                return Fail(people, "Contacts: only one person can be the main contact.");
            return (people, null);
        }

        /// <summary>What saving the people does to the saved ones (<see cref="ContactPlan"/>): a row keeps the saved person of its name.</summary>
        public static ContactPlan PlanContacts(IReadOnlyList<ContactLink> current, IReadOnlyList<ContactDraft> wanted)
        {
            var plan = new ContactPlan([], [], [], []);
            var kept = new HashSet<Guid>();
            foreach (var draft in wanted)
            {
                var link = current.FirstOrDefault(l => !kept.Contains(l.LinkId) && string.Equals(l.Name, draft.Name, StringComparison.OrdinalIgnoreCase));
                if (link is null)
                {
                    plan.Add.Add(draft);
                    continue;
                }
                kept.Add(link.LinkId);
                plan.Keep.Add((link, draft));
            }
            foreach (var link in current.Where(l => !kept.Contains(l.LinkId)))
                (link.IsUsed ? plan.Leave : plan.Remove).Add(link);
            return plan;
        }

        /// <summary>An address kind as typed ("billing", "Shipping", "Other"); null when it is none of them.</summary>
        public static CompanyAddressKind? KindOf(string? text) =>
            Enum.TryParse<CompanyAddressKind>(text?.Trim(), ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : null;

        /// <summary>
        /// The addresses as typed, checked: empty rows are left out; each has a kind (Billing, Shipping or Other), a street and a
        /// country (country: the code typed or chosen to the country's row; null when there is no such country), fits its
        /// columns and is not the same as another row of its kind. The first problem as a sentence, or null.
        /// </summary>
        public static (List<AddressDraft> Addresses, string? Problem) ReadAddresses(IEnumerable<CompanyCardFormData.AddressesRow>? rows,
            Func<string, Guid?> country)
        {
            var addresses = new List<AddressDraft>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var street = Blank(row.Street);
                var city = Blank(row.City);
                var postalCode = Blank(row.PostalCode);
                var region = Blank(row.Region);
                var countryText = Blank(row.Country);
                if (Blank(row.Kind) is null && street is null && city is null && postalCode is null && region is null && countryText is null)
                    continue; // an empty row
                var where = $"Addresses, row {number}";
                if (KindOf(row.Kind) is not CompanyAddressKind kind)
                    return Fail(addresses, $"{where}: choose what it is for - Billing, Shipping or Other.");
                if (street is null)
                    return Fail(addresses, $"{where}: give the street.");
                if (street.Length > Address.LineLength || city is { Length: > Address.PlaceLength } || region is { Length: > Address.PlaceLength }
                    || postalCode is { Length: > Address.PostalCodeLength })
                    return Fail(addresses, $"{where}: a part of the address is too long (street {Address.LineLength}, city and region {Address.PlaceLength}, postcode {Address.PostalCodeLength} characters).");
                if (countryText is null)
                    return Fail(addresses, $"{where}: choose the country.");
                if (country(countryText) is not Guid countryId)
                    return Fail(addresses, $"{where}: there is no country \"{countryText}\"; choose one from the list.");
                var draft = new AddressDraft(kind, street, city, postalCode, region, countryId, number);
                if (addresses.FirstOrDefault(a => a.Kind == kind && Same(a, draft)) is { } same)
                    return Fail(addresses, $"{where}: the same {kind.ToString().ToLowerInvariant()} address is already on row {same.Row}.");
                addresses.Add(draft);
            }
            return (addresses, null);
        }

        /// <summary>
        /// What saving the addresses does to the saved ones (<see cref="AddressPlan"/>): a row keeps a saved address of its kind
        /// that reads the same; any other row is a new address; the first row of each kind is its default.
        /// </summary>
        public static AddressPlan PlanAddresses(IReadOnlyList<AddressLink> current, IReadOnlyList<AddressDraft> wanted)
        {
            var plan = new AddressPlan([], [], []);
            var kept = new HashSet<Guid>();
            var kinds = new HashSet<CompanyAddressKind>();
            foreach (var draft in wanted)
            {
                var isDefault = kinds.Add(draft.Kind);
                var link = current.FirstOrDefault(l => !kept.Contains(l.LinkId) && l.Kind == draft.Kind && Same(l, draft));
                if (link is null)
                {
                    plan.Add.Add((draft, isDefault));
                    continue;
                }
                kept.Add(link.LinkId);
                plan.Keep.Add((link, isDefault));
            }
            plan.Remove.AddRange(current.Where(l => !kept.Contains(l.LinkId)).Select(l => l.LinkId));
            return plan;
        }

        // Two addresses read the same: their street, city, postcode and region (spaces and case do not matter) and their country.
        private static bool Same(AddressLink link, AddressDraft draft) =>
            link.CountryId == draft.CountryId && Equal(link.Street, draft.Street) && Equal(link.City, draft.City)
            && Equal(link.PostalCode, draft.PostalCode) && Equal(link.Region, draft.Region);

        private static bool Same(AddressDraft a, AddressDraft b) =>
            a.CountryId == b.CountryId && Equal(a.Street, b.Street) && Equal(a.City, b.City) && Equal(a.PostalCode, b.PostalCode) && Equal(a.Region, b.Region);

        private static bool Equal(string? a, string? b) => string.Equals(Blank(a) ?? "", Blank(b) ?? "", StringComparison.OrdinalIgnoreCase);

        /// <summary>A text as kept: trimmed, null when empty.</summary>
        public static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private static (List<T>, string?) Fail<T>(List<T> list, string problem) => (list, problem);
    }
}
