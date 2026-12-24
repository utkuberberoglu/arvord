using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The currencies in use (<see cref="Currency"/>; user decision 2026-10-26): a code as people type it (usd, EUR...) to its
    /// row - an empty one is the default currency (USD at first) -, and the codes for a message. Every form that takes a
    /// currency reads it here; documents keep the row (CurrencyId), not the code.
    /// </summary>
    public static class Currencies
    {
        /// <summary>The currency with this code (case and spaces do not matter); the default one when the code is empty; null when no currency in use has it.</summary>
        public static Currency? ByCode(IProcessData data, string? code)
        {
            var trimmed = code?.Trim().ToUpperInvariant() ?? "";
            return trimmed.Length == 0
                ? data.Query<Currency>().FirstOrDefault(c => c.IsDefault && !c.IsDeleted)
                : data.Query<Currency>().FirstOrDefault(c => c.Code == trimmed && !c.IsDeleted);
        }

        /// <summary>The codes of the currencies in use, in order (for a message).</summary>
        public static string Codes(IProcessData data) =>
            string.Join(", ", data.Query<Currency>().Where(c => !c.IsDeleted).OrderBy(c => c.Code).Select(c => c.Code).ToList());

        /// <summary>Every currency, removed ones too (a document keeps the one it was in), by Id: read once for a list's rows.</summary>
        public static Dictionary<Guid, Currency> All(IProcessData data) => data.Query<Currency>().ToList().ToDictionary(c => c.Id);
    }
}
