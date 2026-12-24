namespace App.Processes.Companies
{
    /// <summary>
    /// The Companies list's Find row read in one place (EXPERIENCE.md "Companies"): Show - which companies by kind, or the ones
    /// removed from use - and Search - a code, name, phone or e-mail that holds the text typed. Pure rules (no data).
    /// </summary>
    public static class CompaniesFind
    {
        public const string CustomersAndSuppliers = "Customers and suppliers";
        public const string Customers = "Customers";
        public const string Suppliers = "Suppliers";
        public const string Removed = "Removed from use";

        /// <summary>Show's choices, in the order offered; Customers and suppliers (every company in use) is the default.</summary>
        public static readonly string[] ShowChoices = [CustomersAndSuppliers, Customers, Suppliers, Removed];

        /// <summary>
        /// Whether a company is shown: Customers and suppliers (also when Show is empty or unknown) - every one in use, our own
        /// company too; Customers / Suppliers - those in use that are one; Removed from use - only those removed.
        /// </summary>
        public static bool Shows(string? show, bool isDeleted, bool isCustomer, bool isSupplier) =>
            (ShowChoices.FirstOrDefault(c => c.Equals(show?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? CustomersAndSuppliers) switch
            {
                Removed => isDeleted,
                Customers => !isDeleted && isCustomer,
                Suppliers => !isDeleted && isSupplier,
                _ => !isDeleted
            };

        /// <summary>Whether the search holds: nothing typed, or the code, the name, the phone or the e-mail holds it (case does not matter).</summary>
        public static bool Matches(string? search, string code, string name, string? phone, string? email)
        {
            var text = search?.Trim() ?? "";
            return text.Length == 0
                || code.Contains(text, StringComparison.OrdinalIgnoreCase)
                || name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || (phone?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
                || (email?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        /// <summary>What a company is, in words: "Our company", "Customer", "Supplier", "Customer, supplier" (the ones it is).</summary>
        public static string KindOf(bool isOwnCompany, bool isCustomer, bool isSupplier)
        {
            var kinds = new List<string>();
            if (isOwnCompany)
                kinds.Add("our company");
            if (isCustomer)
                kinds.Add("customer");
            if (isSupplier)
                kinds.Add("supplier");
            var text = string.Join(", ", kinds);
            return text.Length == 0 ? "" : char.ToUpperInvariant(text[0]) + text[1..];
        }
    }
}
