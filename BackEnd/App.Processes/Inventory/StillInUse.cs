using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>The other party of an order: the supplier of a purchase, the customer of a sale.</summary>
    public enum OrderParty { Supplier, Customer }

    /// <summary>
    /// What Approve checks again on Buy and Sale before an order goes on (it may come days after the order was sent): the
    /// other party is still a supplier / customer in use, and every item on the lines is still in use - one removed from use
    /// meanwhile is sent back or rejected, never ordered. The one place of the rule and its sentences, so Buy and Sale say it
    /// the same way.
    /// </summary>
    public static class StillInUse
    {
        /// <summary>
        /// Why the order cannot go on with this company (null: it can): it is no company, is removed from use, or is no longer
        /// that kind of company ("Larkspur Wood Supplies is no longer a supplier in use: ...").
        /// </summary>
        public static string? PartyProblem(Company? company, OrderParty party)
        {
            var inUse = company is { IsDeleted: false } && (party == OrderParty.Supplier ? company.IsSupplier : company.IsCustomer);
            if (inUse)
                return null;
            var kind = party == OrderParty.Supplier ? "supplier" : "customer";
            return $"{company?.Name ?? "The " + kind} is no longer a {kind} in use: send the order back to choose another one, or reject it.";
        }

        /// <summary><see cref="PartyProblem(Company?, OrderParty)"/> for the company the form names (null: none chosen). Reads only.</summary>
        public static string? PartyProblem(IProcessData data, Guid? companyId, OrderParty party) =>
            PartyProblem(companyId is Guid id ? data.Query<Company>().FirstOrDefault(c => c.Id == id) : null, party);

        /// <summary>Why a line's item cannot be ordered any more: no item in use has its code.</summary>
        public static string ItemProblem(string code) => $"{code} is removed from use: send the order back to take it off, or reject it.";

        /// <summary>
        /// The lines' items not in use (found by the code typed; empty rows left out), each with its sentence, in the lines'
        /// order: an item removed from use is named by its own code, a code no item has as it was typed. Reads only.
        /// </summary>
        public static List<string> ItemProblems(IProcessData data, IEnumerable<string?> codes)
        {
            var typed = codes.Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).ToList();
            var inUse = ItemLines.ByCode(data, typed);
            var missing = typed.Where(c => !inUse.ContainsKey(c)).ToList();
            if (missing.Count == 0)
                return [];
            var stored = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var code in data.Query<Item>().Where(i => missing.Contains(i.Code)).Select(i => i.Code).ToList())
                stored.TryAdd(code, code);
            return missing.Select(c => ItemProblem(stored.GetValueOrDefault(c, c))).ToList();
        }
    }
}
